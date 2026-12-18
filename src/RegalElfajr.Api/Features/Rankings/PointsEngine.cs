using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Summarized log contribution for one user on one Gregorian date (without 7-day streak bonus).</summary>
public readonly record struct DayLogSummary(int BasePoints, bool FajrMosque);

/// <summary>Aggregated ranking metrics for one user inside a month window.</summary>
public sealed record MonthStats(int FajrMosqueDays, int Points, int LongestStreak);

/// <summary>
/// Pure PRD §7 points, streak, and bonus calculation matching the client's <c>core/habits.ts</c>
/// and <c>core/stats.service.ts</c> (<c>tests/RegalElfajr.Tests/Fixtures/points-vectors.json</c>).
/// </summary>
public static class PointsEngine
{
    public const int FajrMosquePoints = 10;
    public const int FajrHomePoints = 4;
    public const int OtherPrayerMosquePoints = 3;
    public const int QuranGoalPoints = 3;
    public const int AzkarPoints = 2;
    public const int FastPoints = 5;
    public const int RamadanFastPoints = 10;
    public const int FajrStreakBonus = 10;
    public const int FajrStreakBonusEvery = 7;

    /// <summary>True when a habit earns points on <paramref name="date"/> at <paramref name="hijriOffset"/>.</summary>
    public static bool CountsOnDay(string habitKey, DateOnly date, int hijriOffset = 0) => habitKey switch
    {
        "fast_mon_thu" => date.DayOfWeek is DayOfWeek.Monday or DayOfWeek.Thursday,
        "fast_white" => HijriCalendar.ToHijri(date, hijriOffset).Day is 13 or 14 or 15,
        _ => true,
    };

    /// <summary>Points for one logged habit without day-of-week or Hijri-day checks.</summary>
    public static int BasePointsFor(string habitKey, int value, int quranGoal) => habitKey switch
    {
        HabitKeys.Fajr => value == 2 ? FajrMosquePoints : value == 1 ? FajrHomePoints : 0,
        "dhuhr" or "asr" or "maghrib" or "isha" => value == 2 ? OtherPrayerMosquePoints : 0,
        HabitKeys.Quran => quranGoal > 0 && value >= quranGoal ? QuranGoalPoints : 0,
        "azkar_am" or "azkar_pm" => value >= 1 ? AzkarPoints : 0,
        "fast_mon_thu" or "fast_white" => value >= 1 ? FastPoints : 0,
        "fast_ramadan" => value >= 1 ? RamadanFastPoints : 0,
        _ => 0,
    };

    /// <summary>Points for one habit logged on <paramref name="date"/> with full day/Hijri enforcement.</summary>
    public static int PointsFor(string habitKey, int value, int quranGoal, DateOnly date, int hijriOffset = 0) =>
        CountsOnDay(habitKey, date, hijriOffset) ? BasePointsFor(habitKey, value, quranGoal) : 0;

    /// <summary>Number of consecutive Fajr-in-the-mosque days ending on <paramref name="date"/>.</summary>
    public static int RunEndingAt(IReadOnlySet<DateOnly> mosqueDays, DateOnly date)
    {
        var count = 0;
        for (var d = date; mosqueDays.Contains(d); d = d.AddDays(-1))
        {
            count++;
        }
        return count;
    }

    /// <summary>Computes stats from raw per-day habit logs, clipping at <paramref name="visibleFrom"/> when set.</summary>
    public static MonthStats Compute(
        IReadOnlyDictionary<DateOnly, IReadOnlyDictionary<string, int>> days,
        DateOnly from,
        DateOnly to,
        int quranGoal,
        int runBefore = 0,
        int hijriOffset = 0,
        DateOnly? visibleFrom = null)
    {
        var effectiveFrom = visibleFrom is { } v && v > from ? v : from;
        var summarized = new Dictionary<DateOnly, DayLogSummary>();
        foreach (var (date, habits) in days)
        {
            if (date < effectiveFrom || date > to)
            {
                continue;
            }
            var basePoints = 0;
            var mosque = false;
            foreach (var (habitKey, value) in habits)
            {
                basePoints += PointsFor(habitKey, value, quranGoal, date, hijriOffset);
                if (habitKey == HabitKeys.Fajr && value == 2)
                {
                    mosque = true;
                }
            }
            summarized[date] = new DayLogSummary(basePoints, mosque);
        }
        return Compute(summarized, from, to, runBefore, visibleFrom);
    }

    /// <summary>
    /// Computes stats from pre-summarized daily entries.
    /// Decision 8: when <paramref name="visibleFrom"/> is after <paramref name="from"/>, the streak run resets at <paramref name="visibleFrom"/>.
    /// </summary>
    public static MonthStats Compute(
        IReadOnlyDictionary<DateOnly, DayLogSummary> days,
        DateOnly from,
        DateOnly to,
        int runBefore = 0,
        DateOnly? visibleFrom = null)
    {
        var effectiveFrom = visibleFrom is { } v && v > from ? v : from;
        if (effectiveFrom > to)
        {
            return new MonthStats(0, 0, 0);
        }

        // Clip pre-join streak so a group board never reveals days logged before joining.
        var totalRun = effectiveFrom > from ? 0 : runBefore;
        var inRangeRun = 0;
        var longestStreak = 0;
        var fajrMosqueDays = 0;
        var points = 0;

        for (var d = effectiveFrom; d <= to; d = d.AddDays(1))
        {
            if (days.TryGetValue(d, out var day))
            {
                points += day.BasePoints;
                if (day.FajrMosque)
                {
                    fajrMosqueDays++;
                    totalRun++;
                    inRangeRun++;
                    if (inRangeRun > longestStreak)
                    {
                        longestStreak = inRangeRun;
                    }
                    if (totalRun % FajrStreakBonusEvery == 0)
                    {
                        points += FajrStreakBonus;
                    }
                    continue;
                }
            }

            totalRun = 0;
            inRangeRun = 0;
        }

        return new MonthStats(fajrMosqueDays, points, longestStreak);
    }
}
