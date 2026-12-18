using RegalElfajr.Api.Features.Rankings;

namespace RegalElfajr.Tests.Rankings;

public class RankingOrderTests
{
    private static readonly Guid U1 = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid U2 = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid U3 = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly Guid U4 = Guid.Parse("00000000-0000-0000-0000-000000000004");
    private static readonly Guid U5 = Guid.Parse("00000000-0000-0000-0000-000000000005");

    [Fact]
    public void More_mosque_days_beat_more_points()
    {
        var ranked = RankingOrder.Rank([
            new(U1, FajrMosqueDays: 5, Points: 500, LongestStreak: 5),
            new(U2, FajrMosqueDays: 6, Points: 60, LongestStreak: 2),
        ]);
        Assert.Equal([U2, U1], ranked.Select(r => r.UserId));
    }

    [Fact]
    public void Equal_days_order_by_more_points_then_longer_streak()
    {
        var ranked = RankingOrder.Rank([
            new(U1, FajrMosqueDays: 10, Points: 200, LongestStreak: 4),
            new(U2, FajrMosqueDays: 10, Points: 200, LongestStreak: 7),
            new(U3, FajrMosqueDays: 10, Points: 210, LongestStreak: 2),
        ]);
        Assert.Equal([U3, U2, U1], ranked.Select(r => r.UserId));
    }

    [Fact]
    public void Full_tie_uses_competition_ranking_1_2_2_4_listed_by_userId()
    {
        var ranked = RankingOrder.Rank([
            new(U4, FajrMosqueDays: 10, Points: 100, LongestStreak: 5),
            new(U3, FajrMosqueDays: 15, Points: 150, LongestStreak: 5),
            new(U2, FajrMosqueDays: 15, Points: 150, LongestStreak: 5),
            new(U1, FajrMosqueDays: 20, Points: 200, LongestStreak: 10),
        ]);

        Assert.Equal([1, 2, 2, 4], ranked.Select(r => r.Rank));
        Assert.Equal([U1, U2, U3, U4], ranked.Select(r => r.UserId));
    }

    [Fact]
    public void Zero_mosque_days_are_not_ranked_even_with_points()
    {
        var ranked = RankingOrder.Rank([
            new(U1, FajrMosqueDays: 0, Points: 999, LongestStreak: 0),
            new(U2, FajrMosqueDays: 1, Points: 10, LongestStreak: 1),
        ]);
        var row = Assert.Single(ranked);
        Assert.Equal(U2, row.UserId);
        Assert.Equal(1, row.Rank);
    }

    [Fact]
    public void Top_includes_all_ties_at_cutoff_and_caps_at_200()
    {
        var tieInput = Enumerable.Range(1, 5)
            .Select(i => new UserMonthStats(
                Guid.Parse($"00000000-0000-0000-0000-{i:D12}"),
                FajrMosqueDays: i == 1 ? 20 : 10,
                Points: 100,
                LongestStreak: 5))
            .ToArray();
        var ranked = RankingOrder.Rank(tieInput);

        // Cutoff is 2: rank 1 + four rows tied at rank 2 -> all 5 rows returned.
        var top2 = RankingOrder.Top(ranked, 2);
        Assert.Equal(5, top2.Count);

        // 250 tied users capped at 200.
        var many = Enumerable.Range(1, 250)
            .Select(i => new UserMonthStats(
                Guid.Parse($"00000000-0000-0000-0000-{i:D12}"),
                FajrMosqueDays: 10,
                Points: 100,
                LongestStreak: 5))
            .ToArray();
        var rankedMany = RankingOrder.Rank(many);
        Assert.Equal(200, RankingOrder.Top(rankedMany, 100).Count);
        Assert.Equal(200, RankingOrder.Top(rankedMany, 500).Count);
    }
}
