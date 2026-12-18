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

    public static byte[] HashEndpoint(string endpoint) => SHA256.HashData(Encoding.UTF8.GetBytes(endpoint));

    private static bool AuthMatches(string stored, string given) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(given));

    /// <summary>Creates the row, or updates it when the auth secret matches. Never moves the watermark.</summary>
    public async Task<UpsertOutcome> UpsertAsync(PushSubscriptionRequest r, Guid? userId = null, CancellationToken ct = default)
    {
        var hash = HashEndpoint(r.Endpoint);
        var now = time.GetUtcNow();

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
            Apply(row, r, now, userId);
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
        Apply(existing, r, now, userId);
        await db.SaveChangesAsync(ct);
        return UpsertOutcome.Updated;
    }

    private static void Apply(PushSubscription row, PushSubscriptionRequest r, DateTimeOffset now, Guid? userId)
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
        row.UpdatedAt = now;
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
    public async Task SetFajrLoggedAsync(string endpoint, string auth, DateOnly date, bool logged, CancellationToken ct = default)
    {
        var row = await FindAuthedAsync(endpoint, auth, ct);
        if (row is null) return;

        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(row.TimeZone, out var tz) ? tz : TimeZoneInfo.Utc;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone).DateTime);
        if (Math.Abs(date.DayNumber - today.DayNumber) > 1) return;

        if (logged) row.FajrLoggedOn = date;
        else if (row.FajrLoggedOn == date) row.FajrLoggedOn = null;
        else return;

        await db.SaveChangesAsync(ct);
    }

    private sealed class Counter { public int Count; }

    /// <summary>3 test notifications per 10 minutes per endpoint (the IP limiter cannot see the endpoint).</summary>
    public bool TryTakeTestQuota(string endpoint)
    {
        var key = "pushtest:" + Convert.ToHexString(HashEndpoint(endpoint));
        var counter = cache.GetOrCreate(key, e =>
        {
            e.AbsoluteExpirationRelativeToNow = TestWindow;
            return new Counter();
        })!;
        lock (counter)
        {
            if (counter.Count >= TestsPerWindow) return false;
            counter.Count++;
            return true;
        }
    }
}
