namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Unsorted stats for one user ready for ranking.</summary>
public sealed record UserMonthStats(Guid UserId, int FajrMosqueDays, int Points, int LongestStreak);

/// <summary>One ranked entry produced by <see cref="RankingOrder"/>.</summary>
public sealed record RankedRow(int Rank, Guid UserId, int FajrMosqueDays, int Points, int LongestStreak);

/// <summary>
/// PRD §7 ranking rules: ≥ 1 mosque day; mosque days desc → points desc → longest streak desc → userId asc;
/// standard competition ranking (1, 2, 2, 4); top N includes cutoff ties and caps at 200 rows.
/// </summary>
public static class RankingOrder
{
    public const int MaxRows = 200;

    public static RankedRow[] Rank(IEnumerable<UserMonthStats> stats)
    {
        var ordered = stats
            .Where(s => s.FajrMosqueDays >= 1)
            .OrderByDescending(s => s.FajrMosqueDays)
            .ThenByDescending(s => s.Points)
            .ThenByDescending(s => s.LongestStreak)
            .ThenBy(s => s.UserId)
            .ToArray();

        var result = new RankedRow[ordered.Length];
        for (var i = 0; i < ordered.Length; i++)
        {
            var cur = ordered[i];
            var rank = i > 0
                && ordered[i - 1].FajrMosqueDays == cur.FajrMosqueDays
                && ordered[i - 1].Points == cur.Points
                && ordered[i - 1].LongestStreak == cur.LongestStreak
                ? result[i - 1].Rank
                : i + 1;

            result[i] = new RankedRow(rank, cur.UserId, cur.FajrMosqueDays, cur.Points, cur.LongestStreak);
        }

        return result;
    }

    public static IReadOnlyList<RankedRow> Top(IReadOnlyList<RankedRow> ranked, int limit)
    {
        var cappedLimit = Math.Clamp(limit, 0, MaxRows);
        return ranked.Where(r => r.Rank <= cappedLimit).Take(MaxRows).ToArray();
    }
}
