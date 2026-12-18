using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>
/// Short-lived cache for monthly ranking ledgers: 5-minute TTL, one computation per key at a time,
/// failures are never cached. M4 caches ledgers under <c>GlobalKey(hy, hm) + ":" + from</c>; names and
/// <c>ShowOnLeaderboard</c> are projected per request so hiding a name takes effect immediately without invalidation.
/// Freshness comes from a stamp in the entry (the IMemoryCache expiry is only cleanup), so it follows the TimeProvider.
/// </summary>
public sealed class LeaderboardCache(IMemoryCache memory, TimeProvider time)
{
    public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

    private sealed record Entry(object? Value, DateTimeOffset At);

    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    /// <summary>Key of the global board for a Hijri month.</summary>
    public static string GlobalKey(int hijriYear, int hijriMonth) => $"board:global:{hijriYear}-{hijriMonth:D2}";

    /// <summary>Key of one group's board for a Hijri month.</summary>
    public static string GroupKey(Guid groupId, int hijriYear, int hijriMonth) => $"board:group:{groupId:N}:{hijriYear}-{hijriMonth:D2}";

    public async Task<T> GetOrCreateAsync<T>(string key, Func<CancellationToken, Task<T>> factory, CancellationToken ct)
    {
        if (TryGetFresh(key, out T? hit)) return hit!;

        var gate = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (TryGetFresh(key, out hit)) return hit!;
            var value = await factory(ct);
            memory.Set(key, new Entry(value, time.GetUtcNow()), Ttl * 2);
            return value;
        }
        finally
        {
            gate.Release();
        }
    }

    public void Invalidate(string key) => memory.Remove(key);

    private bool TryGetFresh<T>(string key, out T? value)
    {
        if (memory.TryGetValue(key, out Entry? entry) && entry is not null && time.GetUtcNow() - entry.At < Ttl && entry.Value is T typed)
        {
            value = typed;
            return true;
        }
        value = default;
        return false;
    }
}
