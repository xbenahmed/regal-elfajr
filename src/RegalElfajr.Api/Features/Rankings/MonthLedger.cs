using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Diagnostic counter incremented whenever a <see cref="MonthLedger"/> is built from the database.</summary>
public sealed class RankingLedgerCounter
{
    private int _builds;
    public int Builds => Volatile.Read(ref _builds);
    public void Increment() => Interlocked.Increment(ref _builds);
}

/// <summary>
/// Cached in-memory snapshot of one Hijri month's daily log summaries (without streak bonuses) and pre-month
/// mosque runs, built once per <c>(hy, hm, from)</c> and reused across global and group ranking queries.
/// </summary>
public sealed class MonthLedger
{
    public const int MaxLookbackDays = 400;
    public const int LookbackChunkDays = 63;

    private sealed record UserLedger(Dictionary<DateOnly, DayLogSummary> Days, int RunBefore, int QuranGoal);

    private readonly Dictionary<Guid, UserLedger> _users;
    private readonly Lazy<RankedRow[]> _globalRanked;

    private MonthLedger(DateOnly from, DateOnly to, int hijriOffset, Dictionary<Guid, UserLedger> users)
    {
        From = from;
        To = to;
        HijriOffset = hijriOffset;
        _users = users;
        _globalRanked = new Lazy<RankedRow[]>(() => RankingOrder.Rank(
            _users.Select(kv =>
            {
                var stats = PointsEngine.Compute(kv.Value.Days, From, To, kv.Value.RunBefore);
                return new UserMonthStats(kv.Key, stats.FajrMosqueDays, stats.Points, stats.LongestStreak);
            })));
    }

    public DateOnly From { get; }
    public DateOnly To { get; }
    public int HijriOffset { get; }

    /// <summary>All users globally ranked (≥ 1 mosque day) for this month.</summary>
    public RankedRow[] GlobalRanked => _globalRanked.Value;

    /// <summary>Computes stats for one user, clipped to <paramref name="visibleFrom"/> (Decision 8) when given.</summary>
    public MonthStats StatsFor(Guid userId, DateOnly? visibleFrom = null) =>
        _users.TryGetValue(userId, out var u)
            ? PointsEngine.Compute(u.Days, From, To, u.RunBefore, visibleFrom)
            : new MonthStats(0, 0, 0);

    public static async Task<MonthLedger> BuildAsync(
        AppDbContext db,
        DateOnly from,
        DateOnly to,
        int hijriOffset,
        DateOnly today,
        CancellationToken ct = default)
    {
        var effectiveEnd = to < today ? to : today;
        if (effectiveEnd < from)
        {
            return new MonthLedger(from, to, hijriOffset, new Dictionary<Guid, UserLedger>());
        }

        // Uses IX_DailyLogs_Date INCLUDE (UserId, HabitKey, Value).
        var rows = await db.DailyLogs.AsNoTracking()
            .Where(l => l.Date >= from && l.Date <= effectiveEnd)
            .Select(l => new { l.UserId, l.Date, l.HabitKey, l.Value })
            .ToListAsync(ct);

        if (rows.Count == 0)
        {
            return new MonthLedger(from, to, hijriOffset, new Dictionary<Guid, UserLedger>());
        }

        var goals = await db.UserHabits.AsNoTracking()
            .Where(h => h.HabitKey == HabitKeys.Quran && h.DailyTarget != null)
            .Select(h => new { h.UserId, Target = h.DailyTarget!.Value })
            .ToDictionaryAsync(x => x.UserId, x => x.Target, ct);

        var daysByUser = new Dictionary<Guid, Dictionary<DateOnly, DayLogSummary>>();
        var runBefores = new Dictionary<Guid, int>();

        foreach (var r in rows)
        {
            if (!daysByUser.TryGetValue(r.UserId, out var userDays))
            {
                userDays = new Dictionary<DateOnly, DayLogSummary>();
                daysByUser[r.UserId] = userDays;
            }

            var goal = goals.TryGetValue(r.UserId, out var g) ? g : 5;
            var pts = PointsEngine.PointsFor(r.HabitKey, r.Value, goal, r.Date, hijriOffset);
            var isMosque = r.HabitKey == HabitKeys.Fajr && r.Value == 2;

            userDays.TryGetValue(r.Date, out var cur);
            userDays[r.Date] = new DayLogSummary(cur.BasePoints + pts, cur.FajrMosque || isMosque);
        }

        // Only users with Fajr in the mosque on day `from` can carry a streak across the month boundary.
        var openUsers = daysByUser
            .Where(kv => kv.Value.TryGetValue(from, out var d) && d.FajrMosque)
            .Select(kv => kv.Key)
            .ToHashSet();

        if (openUsers.Count > 0)
        {
            await LoadRunBeforeAsync(db, from, openUsers, runBefores, ct);
        }

        var ledgers = new Dictionary<Guid, UserLedger>(daysByUser.Count);
        foreach (var (uid, userDays) in daysByUser)
        {
            ledgers[uid] = new UserLedger(
                userDays,
                runBefores.GetValueOrDefault(uid),
                goals.GetValueOrDefault(uid, 5));
        }

        return new MonthLedger(from, to, hijriOffset, ledgers);
    }

    private static async Task LoadRunBeforeAsync(
        AppDbContext db,
        DateOnly from,
        HashSet<Guid> openUsers,
        Dictionary<Guid, int> runBefores,
        CancellationToken ct)
    {
        var minDate = from.AddDays(-MaxLookbackDays);
        var chunkEnd = from.AddDays(-1);

        while (openUsers.Count > 0 && chunkEnd >= minDate)
        {
            var rawStart = chunkEnd.AddDays(-(LookbackChunkDays - 1));
            var chunkFrom = rawStart < minDate ? minDate : rawStart;

            var mosqueDates = await db.DailyLogs.AsNoTracking()
                .Where(l => l.Date >= chunkFrom && l.Date <= chunkEnd && l.HabitKey == HabitKeys.Fajr && l.Value == 2)
                .Select(l => new { l.UserId, l.Date })
                .ToListAsync(ct);

            var byUser = new Dictionary<Guid, HashSet<DateOnly>>();
            foreach (var row in mosqueDates)
            {
                if (!openUsers.Contains(row.UserId))
                {
                    continue;
                }
                if (!byUser.TryGetValue(row.UserId, out var set))
                {
                    set = new HashSet<DateOnly>();
                    byUser[row.UserId] = set;
                }
                set.Add(row.Date);
            }

            foreach (var uid in openUsers.ToArray())
            {
                byUser.TryGetValue(uid, out var set);
                var count = runBefores.GetValueOrDefault(uid);
                var broken = false;
                for (var d = chunkEnd; d >= chunkFrom; d = d.AddDays(-1))
                {
                    if (set is not null && set.Contains(d))
                    {
                        count++;
                    }
                    else
                    {
                        broken = true;
                        break;
                    }
                }
                runBefores[uid] = count;
                if (broken)
                {
                    openUsers.Remove(uid);
                }
            }

            chunkEnd = chunkFrom.AddDays(-1);
        }
    }
}
