using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Push;

public enum UpsertOutcome { Created, Updated, Conflict }

/// <summary>Stores, finds and removes anonymous push registrations. Inputs are validated by the caller.</summary>
public class PushSubscriptionService(AppDbContext db, TimeProvider time, IMemoryCache cache)
{
    public const int TestsPerWindow = 3;
    public static readonly TimeSpan TestWindow = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ScheduledTestWindow = TimeSpan.FromHours(1);
    public static readonly TimeSpan ScheduledTestDelay = TimeSpan.FromMinutes(2);

    public static byte[] HashEndpoint(string endpoint) => SHA256.HashData(Encoding.UTF8.GetBytes(endpoint));

    public static string ShortId(Guid id) => id.ToString("N")[..8];

    private static bool AuthMatches(string stored, string given) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(given));

    /// <summary>Creates the row, or updates it when the auth secret matches. Drops <c>ReplacesEndpoint</c> when authorized.</summary>
    public async Task<UpsertOutcome> UpsertAsync(
        PushSubscriptionRequest r,
        Guid? userId = null,
        string? deviceHint = null,
        CancellationToken ct = default)
    {
        var hash = HashEndpoint(r.Endpoint);
        var now = time.GetUtcNow();

        if (!string.IsNullOrEmpty(r.ReplacesEndpoint) && r.ReplacesEndpoint != r.Endpoint)
        {
            var oldHash = HashEndpoint(r.ReplacesEndpoint);
            var oldRow = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.EndpointHash == oldHash, ct);
            if (oldRow is not null && (
                (!string.IsNullOrEmpty(r.ReplacesAuth) && AuthMatches(oldRow.Auth, r.ReplacesAuth))
                || (userId is not null && oldRow.UserId == userId)))
            {
                db.PushSubscriptions.Remove(oldRow);
                await db.SaveChangesAsync(ct);
            }
        }

        var existing = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.EndpointHash == hash, ct);
        if (existing is null)
        {
            var row = new PushSubscription
            {
                Id = Guid.NewGuid(),
                Endpoint = r.Endpoint,
                EndpointHash = hash,
                CreatedAt = now,
                LastReminderAt = now,
            };
            Apply(row, r, now, userId, deviceHint);
            db.PushSubscriptions.Add(row);
            try
            {
                await db.SaveChangesAsync(ct);
                return UpsertOutcome.Created;
            }
            catch (DbUpdateException)
            {
                // Two PUTs raced into the unique index: the other one won, so update its row.
                db.Entry(row).State = EntityState.Detached;
                existing = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.EndpointHash == hash, ct);
                if (existing is null) throw;
            }
        }

        if (!AuthMatches(existing.Auth, r.Keys.Auth)) return UpsertOutcome.Conflict;
        Apply(existing, r, now, userId, deviceHint);
        await db.SaveChangesAsync(ct);
        return UpsertOutcome.Updated;
    }

    private static void Apply(PushSubscription row, PushSubscriptionRequest r, DateTimeOffset now, Guid? userId, string? deviceHint)
    {
        row.UserId = userId; // the signed-in user, or null for a guest; the latest registration decides
        row.P256dh = r.Keys.P256dh;
        row.Auth = r.Keys.Auth;
        row.Governorate = r.Governorate;
        row.TimeZone = PushEndpointValidator.NormalizeTimeZone(r.TimeZone);
        row.Digits = r.Digits;
        row.FajrMinutes = (short?)r.Reminders.Fajr;
        row.DhuhrMinutes = (short?)r.Reminders.Dhuhr;
        row.AsrMinutes = (short?)r.Reminders.Asr;
        row.MaghribMinutes = (short?)r.Reminders.Maghrib;
        row.IshaMinutes = (short?)r.Reminders.Isha;
        row.FajrLogReminder = r.FajrLogReminder;
        if (r.Azkar is not null)
        {
            row.AzkarAmMinutes = (short?)r.Azkar.Am;
            row.AzkarPmMinutes = (short?)r.Azkar.Pm;
        }
        if (!string.IsNullOrWhiteSpace(deviceHint)) row.DeviceHint = deviceHint;
        row.UpdatedAt = now;
    }

    /// <summary>Pauses or resumes reminders for a subscription WITHOUT deleting the row or changing its EndpointHash.</summary>
    public async Task<PushSubscription?> SetPausedAsync(string endpoint, string auth, bool paused, CancellationToken ct = default)
    {
        var row = await FindAuthedAsync(endpoint, auth, ct);
        if (row is null) return null;
        row.Paused = paused;
        row.UpdatedAt = time.GetUtcNow();
        if (paused)
        {
            row.LastSendStatus = "skipped:paused";
        }
        else
        {
            // Advance watermark on resume so old missed prayers during pause do not burst.
            row.LastReminderAt = row.UpdatedAt;
        }
        await db.SaveChangesAsync(ct);
        return row;
    }

    /// <summary>Records last send outcome for a direct test call (keeps admin status up to date).</summary>
    public async Task RecordDirectResultAsync(Guid id, int? status, string label, CancellationToken ct = default)
    {
        var now = time.GetUtcNow();
        var value = status is null ? label : $"{label}:{status}";
        await db.PushSubscriptions.Where(s => s.Id == id)
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => s.LastSendStatus, value)
                .SetProperty(s => s.LastSendAt, now), ct);
    }

    /// <summary>Schedules a one-shot test reminder processed through the normal scheduler tick (+2 min).</summary>
    public async Task<(PushSubscription? Row, DateTimeOffset? ScheduledFor)> ScheduleTestAsync(string endpoint, string auth, CancellationToken ct = default)
    {
        var row = await FindAuthedAsync(endpoint, auth, ct);
        if (row is null) return (null, null);
        var scheduledFor = time.GetUtcNow().Add(ScheduledTestDelay);
        row.ScheduledTestAt = scheduledFor;
        row.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return (row, scheduledFor);
    }

    /// <summary>Detaches the row from <paramref name="userId"/> (logout). Does nothing when the row belongs to someone else or to nobody.</summary>
    public async Task UnlinkAsync(Guid userId, string endpoint, CancellationToken ct = default)
    {
        var hash = HashEndpoint(endpoint);
        await db.PushSubscriptions.Where(s => s.EndpointHash == hash && s.UserId == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.UserId, (Guid?)null), ct);
    }

    /// <summary>The row for this endpoint when the auth secret matches, else null.</summary>
    public async Task<PushSubscription?> FindAuthedAsync(string endpoint, string auth, CancellationToken ct = default)
    {
        var hash = HashEndpoint(endpoint);
        var row = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.EndpointHash == hash, ct);
        return row is not null && AuthMatches(row.Auth, auth) ? row : null;
    }

    /// <summary>Deletes the row only when the auth matches; otherwise does nothing (callers answer 204 either way).</summary>
    public async Task UnsubscribeAsync(string endpoint, string auth, CancellationToken ct = default)
    {
        var row = await FindAuthedAsync(endpoint, auth, ct);
        if (row is null) return;
        db.PushSubscriptions.Remove(row);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Records whether Fajr is logged for the subscriber's local <paramref name="date"/> (±1 day of local today).</summary>
    public Task SetFajrLoggedAsync(string endpoint, string auth, DateOnly date, bool logged, CancellationToken ct = default) =>
        SetHabitLoggedAsync(endpoint, auth, date, "fajr", logged, ct);

    /// <summary>Records completion of fajr, azkar_am, or azkar_pm for the subscriber's local <paramref name="date"/> (±1 day).</summary>
    public async Task SetHabitLoggedAsync(string endpoint, string auth, DateOnly date, string habit, bool logged, CancellationToken ct = default)
    {
        var row = await FindAuthedAsync(endpoint, auth, ct);
        if (row is null) return;

        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(row.TimeZone, out var tz) ? tz : TimeZoneInfo.Utc;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime);
        if (Math.Abs(date.DayNumber - today.DayNumber) > 1) return;

        switch (habit)
        {
            case "fajr":
                if (logged) row.FajrLoggedOn = date;
                else if (row.FajrLoggedOn == date) row.FajrLoggedOn = null;
                else return;
                break;
            case "azkar_am":
                if (logged) row.AzkarAmLoggedOn = date;
                else if (row.AzkarAmLoggedOn == date) row.AzkarAmLoggedOn = null;
                else return;
                break;
            case "azkar_pm":
                if (logged) row.AzkarPmLoggedOn = date;
                else if (row.AzkarPmLoggedOn == date) row.AzkarPmLoggedOn = null;
                else return;
                break;
            default:
                return;
        }

        await db.SaveChangesAsync(ct);
    }

    public static IReadOnlyList<NextReminderDto> NextRemindersFor(PushSubscription row, DateTimeOffset now, PrayerDayCache days, int count = 3)
    {
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(row.TimeZone, out var tz)
            ? tz
            : TimeZoneInfo.FindSystemTimeZoneById(PushEndpointValidator.DefaultTimeZone);
        var mins = new Dictionary<Domain.Prayer.Prayer, int>(5);
        if (row.FajrMinutes is { } f) mins[Domain.Prayer.Prayer.Fajr] = f;
        if (row.DhuhrMinutes is { } d) mins[Domain.Prayer.Prayer.Dhuhr] = d;
        if (row.AsrMinutes is { } a) mins[Domain.Prayer.Prayer.Asr] = a;
        if (row.MaghribMinutes is { } m) mins[Domain.Prayer.Prayer.Maghrib] = m;
        if (row.IshaMinutes is { } i) mins[Domain.Prayer.Prayer.Isha] = i;
        var prefs = new ReminderPrefs(
            mins, row.Governorate, zone, row.FajrLogReminder, row.FajrLoggedOn,
            row.AzkarAmMinutes, row.AzkarPmMinutes, row.AzkarAmLoggedOn, row.AzkarPmLoggedOn, row.ScheduledTestAt);
        return ReminderScheduler.NextUpcoming(prefs, now, days.Get, count);
    }

    private sealed class Counter { public int Count; }

    /// <summary>3 test notifications per 10 minutes per endpoint (the IP limiter cannot see the endpoint).</summary>
    public bool TryTakeTestQuota(string endpoint) => TakeQuota("pushtest:", endpoint, TestsPerWindow, TestWindow);

    /// <summary>3 scheduled pipeline test reminders per hour per endpoint.</summary>
    public bool TryTakeScheduledTestQuota(string endpoint) => TakeQuota("pushschedtest:", endpoint, TestsPerWindow, ScheduledTestWindow);

    private bool TakeQuota(string prefix, string endpoint, int limit, TimeSpan window)
    {
        var key = prefix + Convert.ToHexString(HashEndpoint(endpoint));
        var counter = cache.GetOrCreate(key, e =>
        {
            e.AbsoluteExpirationRelativeToNow = window;
            return new Counter();
        })!;
        lock (counter)
        {
            if (counter.Count >= limit) return false;
            counter.Count++;
            return true;
        }
    }
}
