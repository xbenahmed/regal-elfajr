using System.Collections.Concurrent;

namespace RegalElfajr.Api.Features.Security;

/// <summary>
/// Tracks HTTP 429 rejections per IP so repeated bursts emit at most one warning log
/// per IP per 5-minute window (IP, normalized path, count), without personal data.
/// </summary>
public sealed class RateLimitWarningTracker(TimeProvider time)
{
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    public const int RepeatThreshold = 2;
    private const int MaxTrackedIps = 4096;

    private readonly ConcurrentDictionary<string, Bucket> _buckets = new(StringComparer.Ordinal);

    private sealed class Bucket
    {
        public readonly object Gate = new();
        public DateTimeOffset WindowStart;
        public int Count;
        public bool Warned;
    }

    public bool TryRecord(string? rawIp, string? rawEndpoint, out int count, out string ip, out string endpoint)
    {
        ip = string.IsNullOrWhiteSpace(rawIp) ? "unknown" : rawIp;
        endpoint = NormalizeEndpoint(rawEndpoint);
        var now = time.GetUtcNow();

        if (_buckets.Count > MaxTrackedIps)
        {
            PruneExpired(now);
        }

        var bucket = _buckets.GetOrAdd(ip, _ => new Bucket { WindowStart = now });
        lock (bucket.Gate)
        {
            if (now - bucket.WindowStart >= Window)
            {
                bucket.WindowStart = now;
                bucket.Count = 0;
                bucket.Warned = false;
            }

            bucket.Count++;
            count = bucket.Count;

            if (bucket.Count >= RepeatThreshold && !bucket.Warned)
            {
                bucket.Warned = true;
                return true;
            }

            return false;
        }
    }

    private void PruneExpired(DateTimeOffset now)
    {
        foreach (var (key, bucket) in _buckets)
        {
            if (now - bucket.WindowStart >= Window)
            {
                _buckets.TryRemove(key, out _);
            }
        }
    }

    private static string NormalizeEndpoint(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "/";
        var q = path.IndexOf('?');
        return q >= 0 ? path[..q] : path;
    }
}
