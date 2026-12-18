using System.Text.Json;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Rankings;

namespace RegalElfajr.Tests.Rankings;

public class PointsEngineTests
{
    private sealed record ExpectedStats(int Points, int FajrMosqueDays, int LongestStreak);

    private sealed record VectorCase(
        string Name,
        int QuranGoal,
        int HijriOffset,
        string From,
        string To,
        List<JsonElement[]> Logs,
        ExpectedStats Expected);

    private sealed record VectorFile(List<VectorCase> Cases);

    private static readonly Lazy<List<VectorCase>> Vectors = new(() =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "points-vectors.json");
        using var stream = File.OpenRead(path);
        var file = JsonSerializer.Deserialize<VectorFile>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        return file.Cases;
    });

    public static IEnumerable<object[]> VectorCases() =>
        Vectors.Value.Select(c => new object[] { c.Name });

    [Theory]
    [MemberData(nameof(VectorCases))]
    public void Matches_shared_points_vector_case(string name)
    {
        var v = Vectors.Value.Single(c => c.Name == name);
        var from = DateOnly.ParseExact(v.From, "yyyy-MM-dd");
        var to = DateOnly.ParseExact(v.To, "yyyy-MM-dd");

        var days = new Dictionary<DateOnly, Dictionary<string, int>>();
        var preMosqueDays = new HashSet<DateOnly>();

        foreach (var entry in v.Logs)
        {
            var date = DateOnly.ParseExact(entry[0].GetString()!, "yyyy-MM-dd");
            var habit = entry[1].GetString()!;
            var value = entry[2].GetInt32();

            if (!days.TryGetValue(date, out var map))
            {
                map = new Dictionary<string, int>(StringComparer.Ordinal);
                days[date] = map;
            }
            map[habit] = value;

            if (date < from && habit == HabitKeys.Fajr && value == 2)
            {
                preMosqueDays.Add(date);
            }
        }

        var readOnlyDays = days.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyDictionary<string, int>)kv.Value);
        var runBefore = PointsEngine.RunEndingAt(preMosqueDays, from.AddDays(-1));
        var actual = PointsEngine.Compute(readOnlyDays, from, to, v.QuranGoal, runBefore, v.HijriOffset);

        Assert.Equal(v.Expected.Points, actual.Points);
        Assert.Equal(v.Expected.FajrMosqueDays, actual.FajrMosqueDays);
        Assert.Equal(v.Expected.LongestStreak, actual.LongestStreak);
    }

    [Fact]
    public void Group_clip_mid_month_and_mid_run_restarts_streak_at_visibleFrom()
    {
        // Global user has 6 mosque days Dec 10..15 + Dec 16 (7th day -> +10 bonus).
        var from = new DateOnly(2026, 12, 10);
        var to = new DateOnly(2026, 12, 20);
        var days = new Dictionary<DateOnly, IReadOnlyDictionary<string, int>>();
        for (var i = 0; i < 11; i++)
        {
            days[from.AddDays(i)] = new Dictionary<string, int> { [HabitKeys.Fajr] = 2 };
        }

        var global = PointsEngine.Compute(days, from, to, 5, runBefore: 0, hijriOffset: 0);
        Assert.Equal(11, global.FajrMosqueDays);
        Assert.Equal(11 * 10 + 10, global.Points); // bonus on Dec 16
        Assert.Equal(11, global.LongestStreak);

        // Joined on Dec 14 (day 5 of month): Dec 10..13 clipped; 7-day run restarts on Dec 14 so bonus shifts to Dec 20.
        var joinedOn = new DateOnly(2026, 12, 14);
        var group = PointsEngine.Compute(days, from, to, 5, runBefore: 0, hijriOffset: 0, visibleFrom: joinedOn);
        Assert.Equal(7, group.FajrMosqueDays);
        Assert.Equal(7 * 10 + 10, group.Points);
        Assert.Equal(7, group.LongestStreak);

        // Joined on Dec 15 (6 days left in range): lacks the bonus entirely.
        var joinedLate = new DateOnly(2026, 12, 15);
        var groupLate = PointsEngine.Compute(days, from, to, 5, runBefore: 0, hijriOffset: 0, visibleFrom: joinedLate);
        Assert.Equal(6, groupLate.FajrMosqueDays);
        Assert.Equal(60, groupLate.Points);
        Assert.Equal(6, groupLate.LongestStreak);
    }

    [Fact]
    public void PointsFor_enforces_fast_white_only_on_hijri_13_14_15()
    {
        // Rajab 1448 starts 2026-12-10 at offset 0. Dec 21 = 12, Dec 22 = 13, Dec 24 = 15, Dec 25 = 16.
        Assert.Equal(0, PointsEngine.PointsFor("fast_white", 1, 5, new DateOnly(2026, 12, 21), 0));
        Assert.Equal(5, PointsEngine.PointsFor("fast_white", 1, 5, new DateOnly(2026, 12, 22), 0));
        Assert.Equal(5, PointsEngine.PointsFor("fast_white", 1, 5, new DateOnly(2026, 12, 24), 0));
        Assert.Equal(0, PointsEngine.PointsFor("fast_white", 1, 5, new DateOnly(2026, 12, 25), 0));

        // Offset +1 shifts Dec 21 to Rajab 13 and Dec 24 to Rajab 16.
        Assert.Equal(5, PointsEngine.PointsFor("fast_white", 1, 5, new DateOnly(2026, 12, 21), 1));
        Assert.Equal(0, PointsEngine.PointsFor("fast_white", 1, 5, new DateOnly(2026, 12, 24), 1));
    }

    [Fact]
    public void PointsFor_scores_ramadan_fasting_ten_points()
    {
        var day = new DateOnly(2026, 12, 24);
        Assert.Equal(10, PointsEngine.PointsFor("fast_ramadan", 1, 5, day, 0));
        Assert.Equal(0, PointsEngine.PointsFor("fast_ramadan", 0, 5, day, 0));
    }
}
