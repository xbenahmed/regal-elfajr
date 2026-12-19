using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

/// <summary>One scheduler tick: stream active subscriptions in batches, spread bursts, send idempotently with backoff retry. Never throws.</summary>
public sealed class PushDispatcher(
    IPushSubscriptionStore store,
    IPushSender sender,
    PrayerDayCache days,
    TimeProvider time,
    IOptions<PushOptions> options,
    ILogger<PushDispatcher> log,
    IServiceScopeFactory? scopes = null)
{
    /// <summary>Runs one tick and returns how many notifications were sent.</summary>
    public async Task<int> TickAsync(CancellationToken ct)
    {
        var o = options.Value;
        if (!o.IsConfigured) return 0;

        try
        {
            var now = time.GetUtcNow();
            days.Trim(DateOnly.FromDateTime(now.UtcDateTime));

            var grace = TimeSpan.FromMinutes(o.GraceMinutes);
            var spread = TimeSpan.FromMinutes(Math.Max(0, o.SpreadMinutes));
            var batchSize = Math.Max(1, o.BatchSize);
            var maxRetries = Math.Max(0, o.MaxRetries);
            var baseDelayMs = Math.Max(0, o.RetryBaseDelayMs);

            var sent = 0;
            Guid? afterId = null;

            while (!ct.IsCancellationRequested)
            {
                var subs = await store.LoadBatchAsync(afterId, batchSize, ct);
                if (subs.Count == 0) break;
                afterId = subs[^1].Id;

                var work = new List<(ActiveSubscription Sub, ScheduleResult Plan, TimeZoneInfo Zone, Governorate Gov)>(subs.Count);
                var outcomes = new ConcurrentBag<SubscriptionOutcome>();

                foreach (var sub in subs)
                {
                    try
                    {
                        var gov = Governorates.Find(sub.Governorate);
                        if (gov is null) continue;
                        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(sub.TimeZone, out var tz)
                            ? tz
                            : TimeZoneInfo.FindSystemTimeZoneById(PushEndpointValidator.DefaultTimeZone);
                        var prefs = new ReminderPrefs(sub.Minutes, sub.Governorate, zone, sub.FajrLogReminder, sub.FajrLoggedOn);
                        var plan = ReminderScheduler.Due(prefs, sub.LastReminderAt, now, days.Get, grace, spread, sub.Id);
                        if (plan.Send.Count > 0 || plan.Watermark != sub.LastReminderAt)
                            work.Add((sub, plan, zone, gov));
                    }
                    catch (Exception ex)
                    {
                        log.LogWarning(ex, "Scheduling failed for a push subscription; skipping it this tick");
                    }
                }

                await Parallel.ForEachAsync(work,
                    new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, o.MaxConcurrency), CancellationToken = ct },
                    async (item, token) =>
                    {
                        var (sub, plan, zone, gov) = item;
                        var gone = false;
                        var failed = false;
                        AsyncServiceScope? workerScope = scopes is null ? null : scopes.CreateAsyncScope();
                        try
                        {
                            // Each concurrent worker gets its own DI scope (and therefore its own AppDbContext).
                            var workerStore = workerScope.HasValue
                                ? workerScope.Value.ServiceProvider.GetRequiredService<IPushSubscriptionStore>()
                                : store;
                            foreach (var reminder in plan.Send)
                            {
                                var prayerKey = reminder.Kind == ReminderKind.FajrLog
                                    ? "fajr_log"
                                    : reminder.Prayer.ToString().ToLowerInvariant();
                                if (!await workerStore.TryClaimSendAsync(sub.Id, prayerKey, reminder.LocalDate, now, token))
                                {
                                    continue;
                                }

                                var copy = ReminderCopy.For(reminder, gov, zone, sub.Digits);
                                var message = new PushMessage(PushPayload.Build(copy, reminder.Tag), reminder.Ttl, reminder.Tag);
                                var result = await SendWithRetryAsync(sub.Target, message, maxRetries, baseDelayMs, token);

                                if (result.Status == PushSendStatus.Sent) Interlocked.Increment(ref sent);
                                else if (result.Status == PushSendStatus.Gone) { gone = true; break; }
                                else
                                {
                                    failed = true;
                                    await workerStore.ReleaseClaimAsync(sub.Id, prayerKey, reminder.LocalDate, token);
                                }
                            }
                        }
                        catch (Exception ex) when (!token.IsCancellationRequested)
                        {
                            log.LogWarning(ex, "Push worker failed for subscription {SubscriptionId}", sub.Id);
                            failed = true;
                        }
                        finally
                        {
                            if (workerScope.HasValue) await workerScope.Value.DisposeAsync();
                        }

                        if (gone)
                        {
                            outcomes.Add(new SubscriptionOutcome(sub.Id, plan.Watermark, sub.FailureCount, Delete: true));
                        }
                        else if (failed)
                        {
                            var count = sub.FailureCount + 1;
                            outcomes.Add(new SubscriptionOutcome(sub.Id, plan.Watermark, count, Delete: count >= o.MaxConsecutiveFailures));
                        }
                        else
                        {
                            var count = plan.Send.Count > 0 ? 0 : sub.FailureCount;
                            outcomes.Add(new SubscriptionOutcome(sub.Id, plan.Watermark, count, Delete: false));
                        }
                    });

                if (!outcomes.IsEmpty) await store.ApplyAsync(outcomes.ToList(), ct);
                if (subs.Count < batchSize) break;
            }

            return sent;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return 0;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Push tick failed");
            return 0;
        }
    }

    private async Task<PushSendResult> SendWithRetryAsync(
        PushTarget target,
        PushMessage message,
        int maxRetries,
        int baseDelayMs,
        CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            PushSendResult result;
            try
            {
                result = await sender.SendAsync(target, message, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "Push send threw (attempt {Attempt})", attempt + 1);
                result = new PushSendResult(PushSendStatus.Failed);
            }

            if (result.Status != PushSendStatus.Failed || attempt >= maxRetries)
            {
                return result;
            }

            if (baseDelayMs > 0)
            {
                var delayMs = baseDelayMs * (1 << attempt);
                await Task.Delay(delayMs, ct);
            }
        }
    }
}
