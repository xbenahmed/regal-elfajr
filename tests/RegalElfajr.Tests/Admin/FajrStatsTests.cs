using RegalElfajr.Api.Features.Admin;

namespace RegalElfajr.Tests.Admin;

public class FajrStatsTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);

    private static Dictionary<DateOnly, int> Days(params (int Ago, int Value)[] rows) =>
        rows.ToDictionary(r => Today.AddDays(-r.Ago), r => r.Value);

    [Fact]
    public void Today_in_the_mosque_counts_today() =>
        Assert.Equal(3, FajrStats.CurrentStreak(Days((0, 2), (1, 2), (2, 2)), Today));

    [Fact]
    public void An_unlogged_today_ends_the_run_yesterday() =>
        Assert.Equal(2, FajrStats.CurrentStreak(Days((1, 2), (2, 2)), Today));

    [Fact]
    public void Today_at_home_means_zero() =>
        Assert.Equal(0, FajrStats.CurrentStreak(Days((0, 1), (1, 2), (2, 2)), Today));

    [Fact]
    public void A_gap_breaks_the_run() =>
        Assert.Equal(2, FajrStats.CurrentStreak(Days((0, 2), (1, 2), (3, 2), (4, 2)), Today));

    [Fact]
    public void The_visible_start_stops_the_run()
    {
        var all = Days((0, 2), (1, 2), (2, 2), (3, 2));
        Assert.Equal(2, FajrStats.CurrentStreak(all, Today, Today.AddDays(-1)));
        Assert.Equal(0, FajrStats.CurrentStreak(all, Today, Today.AddDays(1)));
    }

    [Fact]
    public void No_logs_means_zero() => Assert.Equal(0, FajrStats.CurrentStreak(Days(), Today));
}
