using System.Collections.Concurrent;
using System.Net;

namespace RegalElfajr.Api.Features.Security;

/// <summary>The answer of <see cref="RecoveryAttemptLimiter.Check"/>.</summary>
public readonly record struct RecoveryCheck(bool Allowed, TimeSpan RetryAfter);

/// <summary>
/// Limits guessing of recovery codes: 5 failures per (email, IP) per 15 minutes and 20 failures per email per 24 hours.
/// In memory (one instance; lost on restart, which is acceptable: a code like FJR-7K2M-9QXA carries ~40 bits).
/// Separate from Identity's lockout counter, so guessing codes cannot lock password login.
/// <para>
/// For callers (M2 recover endpoint): call <see cref="Check"/> first and answer 429 + Retry-After when blocked, with the
/// same response for an unknown email; compare the code hash in constant time; call <see cref="RecordFailure"/> on a
/// wrong code and <see cref="RecordSuccess"/> after a right one.
/// </para>
/// </summary>
public sealed class RecoveryAttemptLimiter(TimeProvider time)
{
    public const int PairLimit = 5;
    public static readonly TimeSpan PairWindow = TimeSpan.FromMinutes(15);
    public const int EmailLimit = 20;
    public static readonly TimeSpan EmailWindow = TimeSpan.FromHours(24);
    private const int PruneAbove = 10_000;

    private sealed class Window
    {
        public DateTimeOffset Start;
        public int Count;
    }

    private readonly ConcurrentDictionary<string, Window> _windows = new();

    /// <summary>Number of tracked counters (for tests).</summary>
    public int TrackedKeys => _windows.Count;

    public RecoveryCheck Check(string email, IPAddress? ip)
    {
        var now = time.GetUtcNow();
        var retry = TimeSpan.Zero;
        foreach (var (key, limit, span) in Keys(email, ip))
        {
            if (!_windows.TryGetValue(key, out var w)) continue;
            lock (w)
            {
                var remaining = w.Start + span - now;
                if (remaining > TimeSpan.Zero && w.Count >= limit && remaining > retry) retry = remaining;
            }
        }
        return retry > TimeSpan.Zero ? new RecoveryCheck(false, retry) : new RecoveryCheck(true, TimeSpan.Zero);
    }

    public void RecordFailure(string email, IPAddress? ip)
    {
        var now = time.GetUtcNow();
        if (_windows.Count > PruneAbove) Prune(now);
        foreach (var (key, _, span) in Keys(email, ip))
        {
            var w = _windows.GetOrAdd(key, _ => new Window { Start = now });
            lock (w)
            {
                if (now - w.Start >= span)
                {
                    w.Start = now;
                    w.Count = 0;
                }
                w.Count++;
            }
        }
    }

    public void RecordSuccess(string email, IPAddress? ip)
    {
        foreach (var (key, _, _) in Keys(email, ip)) _windows.TryRemove(key, out _);
    }

    private static IEnumerable<(string Key, int Limit, TimeSpan Window)> Keys(string email, IPAddress? ip)
    {
        var e = email.Trim().ToUpperInvariant();
        yield return ($"pair:{e}|{ip?.ToString() ?? "unknown"}", PairLimit, PairWindow);
        yield return ($"email:{e}", EmailLimit, EmailWindow);
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var (key, w) in _windows)
        {
            var span = key.StartsWith("pair:", StringComparison.Ordinal) ? PairWindow : EmailWindow;
            if (now - w.Start >= span) _windows.TryRemove(key, out _);
        }
    }
}
