using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

public sealed class EfPushSubscriptionStore(AppDbContext db) : IPushSubscriptionStore
{
    public Task<IReadOnlyList<ActiveSubscription>> LoadActiveAsync(CancellationToken ct) =>
        LoadBatchAsync(afterId: null, take: int.MaxValue, ct);

    public async Task<IReadOnlyList<ActiveSubscription>> LoadBatchAsync(Guid? afterId, int take, CancellationToken ct)
    {
        var query = db.PushSubscriptions.AsNoTracking()
            .Where(s => !s.Paused && (
                s.ScheduledTestAt != null
                || s.FajrLogReminder
                || s.FajrMinutes != null || s.DhuhrMinutes != null || s.AsrMinutes != null
                || s.MaghribMinutes != null || s.IshaMinutes != null
                || s.AzkarAmMinutes != null || s.AzkarPmMinutes != null));

        if (afterId is { } last)
        {
            query = query.Where(s => s.Id.CompareTo(last) > 0);
        }

        var rows = await query
            .OrderBy(s => s.Id)
            .Take(Math.Max(1, take))
            .Select(s => new
            {
                s.Id,
                s.Endpoint,
                s.P256dh,
                s.Auth,
                s.Governorate,
                s.TimeZone,
                s.Digits,
                s.FajrMinutes,
                s.DhuhrMinutes,
                s.AsrMinutes,
                s.MaghribMinutes,
                s.IshaMinutes,
                s.FajrLogReminder,
                s.FajrLoggedOn,
                s.AzkarAmMinutes,
                s.AzkarPmMinutes,
                s.AzkarAmLoggedOn,
                s.AzkarPmLoggedOn,
                s.ScheduledTestAt,
                s.LastReminderAt,
                s.FailureCount,
            })
            .ToListAsync(ct);

        return rows.Select(s =>
        {
            var minutes = new Dictionary<Prayer, int>(5);
            if (s.FajrMinutes is { } f) minutes[Prayer.Fajr] = f;
            if (s.DhuhrMinutes is { } d) minutes[Prayer.Dhuhr] = d;
            if (s.AsrMinutes is { } a) minutes[Prayer.Asr] = a;
            if (s.MaghribMinutes is { } m) minutes[Prayer.Maghrib] = m;
            if (s.IshaMinutes is { } i) minutes[Prayer.Isha] = i;
            return new ActiveSubscription(
                s.Id, new PushTarget(s.Endpoint, s.P256dh, s.Auth), s.Governorate, s.TimeZone,
                s.Digits, minutes, s.FajrLogReminder, s.FajrLoggedOn, s.LastReminderAt, s.FailureCount,
                s.AzkarAmMinutes, s.AzkarPmMinutes, s.AzkarAmLoggedOn, s.AzkarPmLoggedOn, s.ScheduledTestAt);
        }).ToList();
    }

    public async Task<bool> TryClaimSendAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, DateTimeOffset now, CancellationToken ct)
    {
        var entry = new PushSendLog
        {
            SubscriptionId = subscriptionId,
            PrayerKey = prayerKey,
            CairoDate = cairoDate,
            SentAt = now,
        };
        db.PushSendLogs.Add(entry);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.Entry(entry).State = EntityState.Detached;
            return false;
        }
    }

    public async Task CompleteClaimAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, int? status, string? error, CancellationToken ct)
    {
        var shortError = error is { Length: > 120 } ? error[..120] : error;
        await db.PushSendLogs
            .Where(l => l.SubscriptionId == subscriptionId && l.PrayerKey == prayerKey && l.CairoDate == cairoDate)
            .ExecuteUpdateAsync(u => u
                .SetProperty(l => l.Status, status)
                .SetProperty(l => l.Error, shortError), ct);
    }

    public async Task ReleaseClaimAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, CancellationToken ct)
    {
        await db.PushSendLogs
            .Where(l => l.SubscriptionId == subscriptionId && l.PrayerKey == prayerKey && l.CairoDate == cairoDate)
            .ExecuteDeleteAsync(ct);
    }

    public async Task ApplyAsync(IReadOnlyList<SubscriptionOutcome> outcomes, CancellationToken ct)
    {
        var deleteIds = outcomes.Where(o => o.Delete).Select(o => o.Id).ToList();
        if (deleteIds.Count > 0)
        {
            foreach (var chunk in deleteIds.Chunk(500))
            {
                await db.PushSubscriptions.Where(s => chunk.Contains(s.Id)).ExecuteDeleteAsync(ct);
            }
        }

        // Group updates by identical outcome values to collapse bulk updates into minimal SQL commands.
        foreach (var group in outcomes.Where(o => !o.Delete).GroupBy(o => (o.Watermark, o.FailureCount, o.LastSendStatus, o.LastSendAt, o.ClearScheduledTest)))
        {
            var ids = group.Select(o => o.Id).ToList();
            foreach (var chunk in ids.Chunk(500))
            {
                var query = db.PushSubscriptions.Where(s => chunk.Contains(s.Id));
                if (group.Key.ClearScheduledTest && group.Key.LastSendStatus is not null)
                {
                    await query.ExecuteUpdateAsync(u => u
                        .SetProperty(s => s.LastReminderAt, group.Key.Watermark)
                        .SetProperty(s => s.FailureCount, group.Key.FailureCount)
                        .SetProperty(s => s.LastSendStatus, group.Key.LastSendStatus)
                        .SetProperty(s => s.LastSendAt, group.Key.LastSendAt)
                        .SetProperty(s => s.ScheduledTestAt, (DateTimeOffset?)null), ct);
                }
                else if (group.Key.ClearScheduledTest)
                {
                    await query.ExecuteUpdateAsync(u => u
                        .SetProperty(s => s.LastReminderAt, group.Key.Watermark)
                        .SetProperty(s => s.FailureCount, group.Key.FailureCount)
                        .SetProperty(s => s.ScheduledTestAt, (DateTimeOffset?)null), ct);
                }
                else if (group.Key.LastSendStatus is not null)
                {
                    await query.ExecuteUpdateAsync(u => u
                        .SetProperty(s => s.LastReminderAt, group.Key.Watermark)
                        .SetProperty(s => s.FailureCount, group.Key.FailureCount)
                        .SetProperty(s => s.LastSendStatus, group.Key.LastSendStatus)
                        .SetProperty(s => s.LastSendAt, group.Key.LastSendAt), ct);
                }
                else
                {
                    await query.ExecuteUpdateAsync(u => u
                        .SetProperty(s => s.LastReminderAt, group.Key.Watermark)
                        .SetProperty(s => s.FailureCount, group.Key.FailureCount), ct);
                }
            }
        }
    }
}
