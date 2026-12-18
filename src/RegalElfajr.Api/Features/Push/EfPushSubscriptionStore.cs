using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

public sealed class EfPushSubscriptionStore(AppDbContext db) : IPushSubscriptionStore
{
    public async Task<IReadOnlyList<ActiveSubscription>> LoadActiveAsync(CancellationToken ct)
    {
        var rows = await db.PushSubscriptions.AsNoTracking()
            .Where(s => s.FajrLogReminder || s.FajrMinutes != null || s.DhuhrMinutes != null || s.AsrMinutes != null
                        || s.MaghribMinutes != null || s.IshaMinutes != null)
            .ToListAsync(ct);

        return rows.Select(s =>
        {
            var minutes = new Dictionary<Prayer, int>();
            if (s.FajrMinutes is { } f) minutes[Prayer.Fajr] = f;
            if (s.DhuhrMinutes is { } d) minutes[Prayer.Dhuhr] = d;
            if (s.AsrMinutes is { } a) minutes[Prayer.Asr] = a;
            if (s.MaghribMinutes is { } m) minutes[Prayer.Maghrib] = m;
            if (s.IshaMinutes is { } i) minutes[Prayer.Isha] = i;
            return new ActiveSubscription(s.Id, new PushTarget(s.Endpoint, s.P256dh, s.Auth), s.Governorate, s.TimeZone,
                s.Digits, minutes, s.FajrLogReminder, s.FajrLoggedOn, s.LastReminderAt, s.FailureCount);
        }).ToList();
    }

    public async Task ApplyAsync(IReadOnlyList<SubscriptionOutcome> outcomes, CancellationToken ct)
    {
        foreach (var o in outcomes)
        {
            if (o.Delete)
            {
                await db.PushSubscriptions.Where(s => s.Id == o.Id).ExecuteDeleteAsync(ct);
                continue;
            }

            // Only these two columns: a concurrent PUT from the browser is never overwritten.
            await db.PushSubscriptions.Where(s => s.Id == o.Id)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(s => s.LastReminderAt, o.Watermark)
                    .SetProperty(s => s.FailureCount, o.FailureCount), ct);
        }
    }
}
