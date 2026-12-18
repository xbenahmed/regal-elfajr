using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

/// <summary>One scheduler tick: find what is due, send it, record the outcome. Never throws.</summary>
public sealed class PushDispatcher(
    IPushSubscriptionStore store,
    IPushSender sender,
    PrayerDayCache days,
    TimeProvider time,
    IOptions<PushOptions> options,
    ILogger<PushDispatcher> log)
{
    /// <summary>Runs one tick and returns how many notifications were sent.</summary>
    public async Task<int> TickAsync(CancellationToken ct)
    {
        var o = options.Value;
        if (!o.IsConfigured) return 0;

        try
        {
            var now = time.GetUtcNow();
            var subs = await store.LoadActiveAsync(ct);
            days.Trim(DateOnly.FromDateTime(now.UtcDateTime));

            var grace = TimeSpan.FromMinutes(o.GraceMinutes);
            var work = new List<(ActiveSubscription Sub, ScheduleResult Plan, TimeZoneInfo Zone, Governorate Gov)>();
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
                    var plan = ReminderScheduler.Due(prefs, sub.LastReminderAt, now, days.Get, grace);
                    if (plan.Send.Count > 0 || plan.Watermark != sub.LastReminderAt)
                        work.Add((sub, plan, zone, gov));
                }
                catch (Exception ex)
                {
                    log.LogWarning(ex, "Scheduling failed for a push subscription; skipping it this tick");
                }
            }

            var sent = 0;
            await Parallel.ForEachAsync(work,
                new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, o.MaxConcurrency), CancellationToken = ct },
                async (item, token) =>
                {
                    var (sub, plan, zone, gov) = item;
                    var gone = false;
                    var failed = false;
                    foreach (var reminder in plan.Send)
                    {
                        var copy = ReminderCopy.For(reminder, gov, zone, sub.Digits);
                        var message = new PushMessage(PushPayload.Build(copy, reminder.Tag), reminder.Ttl, reminder.Tag);
                        PushSendResult result;
                        try
                        {
                            result = await sender.SendAsync(sub.Target, message, token);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
                        {
                            log.LogWarning(ex, "Push send threw");
                            result = new PushSendResult(PushSendStatus.Failed);
                        }

                        if (result.Status == PushSendStatus.Sent) Interlocked.Increment(ref sent);
                        else if (result.Status == PushSendStatus.Gone) { gone = true; break; }
                        else failed = true;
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
}
