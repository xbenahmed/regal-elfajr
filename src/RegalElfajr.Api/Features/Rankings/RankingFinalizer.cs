using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Finalizes ended Hijri months once into immutable global and active-group snapshots.</summary>
public interface IRankingFinalizer
{
    Task<bool> EnsureFinalizedAsync(int hy, int hm, CancellationToken ct = default);
    Task FinalizePreviousIfDueAsync(CancellationToken ct = default);
}

/// <summary>Exactly-once singleton finalizer guarded by a lock and the <see cref="RankingMonth"/> primary key.</summary>
public sealed class RankingFinalizer(
    IServiceScopeFactory scopes,
    LeaderboardCache cache,
    TimeProvider time,
    ILogger<RankingFinalizer> logger) : IRankingFinalizer
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ConcurrentDictionary<(int Hy, int Hm), byte> _knownFinal = new();

    public async Task FinalizePreviousIfDueAsync(CancellationToken ct = default)
    {
        int prevHy, prevHm;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var cal = scope.ServiceProvider.GetRequiredService<RankingCalendar>();
            var cur = await cal.CurrentAsync(ct);
            if (cur.Year == HijriCalendar.MinYear && cur.Month == 1)
            {
                return;
            }
            (prevHy, prevHm) = HijriCalendar.Shift(cur.Year, cur.Month, -1);
        }

        await EnsureFinalizedAsync(prevHy, prevHm, ct);
    }

    public async Task<bool> EnsureFinalizedAsync(int hy, int hm, CancellationToken ct = default)
    {
        HijriCalendar.ValidateMonth(hy, hm);
        if (_knownFinal.ContainsKey((hy, hm)))
        {
            return true;
        }

        await _lock.WaitAsync(ct);
        try
        {
            if (_knownFinal.ContainsKey((hy, hm)))
            {
                return true;
            }

            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cal = scope.ServiceProvider.GetRequiredService<RankingCalendar>();

            if (await db.RankingMonths.AsNoTracking().AnyAsync(m => m.HijriYear == hy && m.HijriMonth == hm, ct))
            {
                _knownFinal[(hy, hm)] = 1;
                return true;
            }

            var info = await cal.GetMonthAsync(hy, hm, ct);
            var now = time.GetUtcNow();
            if (now < info.FinalizesAt)
            {
                return false;
            }

            // Rebuild compact MonthlyUserStat from raw DailyLog right before finalization (guarantees parity).
            var statsSvc = scope.ServiceProvider.GetService<MonthlyUserStatService>();
            if (statsSvc is not null)
            {
                await statsSvc.RebuildMonthAsync(hy, hm, ct);
            }

            // Build ledger strictly over [info.From, info.To] using today = info.To so logs after info.To are excluded.
            var ledger = await MonthLedger.BuildAsync(db, info.From, info.To, info.Offset, info.To, ct);
            var globalRanked = ledger.GlobalRanked;

            var activeGroupIds = await db.Groups.AsNoTracking()
                .Where(g => g.IsActive)
                .Select(g => g.Id)
                .ToListAsync(ct);

            var membersByGroup = activeGroupIds.Count == 0
                ? new Dictionary<Guid, List<(Guid UserId, DateOnly JoinedOn)>>()
                : (await db.GroupMembers.AsNoTracking()
                        .Where(m => activeGroupIds.Contains(m.GroupId))
                        .Select(m => new { m.GroupId, m.UserId, m.JoinedOn })
                        .ToListAsync(ct))
                    .GroupBy(m => m.GroupId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(x => (x.UserId, x.JoinedOn)).ToList());

            var header = new RankingMonth
            {
                HijriYear = hy,
                HijriMonth = hm,
                FromDate = info.From,
                ToDate = info.To,
                HijriOffset = info.Offset,
                FinalizedAt = now,
                RankedUsers = globalRanked.Length,
            };
            db.RankingMonths.Add(header);

            var rowCount = 0;
            foreach (var r in globalRanked)
            {
                db.MonthlyRankings.Add(ToEntity(hy, hm, groupId: null, r));
                rowCount++;
            }

            foreach (var gid in activeGroupIds)
            {
                if (!membersByGroup.TryGetValue(gid, out var members))
                {
                    continue;
                }
                var groupRanked = RankingOrder.Rank(members.Select(m =>
                {
                    var s = ledger.StatsFor(m.UserId, m.JoinedOn);
                    return new UserMonthStats(m.UserId, s.FajrMosqueDays, s.Points, s.LongestStreak);
                }));
                foreach (var r in groupRanked)
                {
                    db.MonthlyRankings.Add(ToEntity(hy, hm, gid, r));
                    rowCount++;
                }
            }

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                await using var checkScope = scopes.CreateAsyncScope();
                var checkDb = checkScope.ServiceProvider.GetRequiredService<AppDbContext>();
                if (await checkDb.RankingMonths.AsNoTracking().AnyAsync(m => m.HijriYear == hy && m.HijriMonth == hm, ct))
                {
                    return true;
                }
                throw;
            }

            cache.Invalidate($"{LeaderboardCache.GlobalKey(hy, hm)}:{info.From:yyyy-MM-dd}");
            _knownFinal[(hy, hm)] = 1;
            logger.LogInformation(
                "Finalized rankings for {Hy}/{Hm}: globalCount={GlobalCount}, groupCount={GroupCount}, totalRows={RowCount}",
                hy, hm, globalRanked.Length, activeGroupIds.Count, rowCount);
            return true;
        }
        finally
        {
            _lock.Release();
        }
    }

    private static MonthlyRanking ToEntity(int hy, int hm, Guid? groupId, RankedRow r) => new()
    {
        HijriYear = hy,
        HijriMonth = hm,
        GroupId = groupId,
        UserId = r.UserId,
        Rank = r.Rank,
        FajrMosqueDays = r.FajrMosqueDays,
        Points = r.Points,
        LongestStreak = r.LongestStreak,
    };
}
