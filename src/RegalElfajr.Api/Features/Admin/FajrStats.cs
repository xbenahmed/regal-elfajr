namespace RegalElfajr.Api.Features.Admin;

/// <summary>Server copy of the client's <c>currentStreak</c> (core/stats.service.ts): consecutive Fajr-in-the-mosque days.</summary>
public static class FajrStats
{
    /// <summary>
    /// The run ends today when today has a Fajr log (any value), else yesterday. A day counts when its value is 2.
    /// With <paramref name="from"/> (a group admin's visible start) the run never reaches earlier days.
    /// </summary>
    public static int CurrentStreak(IReadOnlyDictionary<DateOnly, int> fajrByDate, DateOnly today, DateOnly? from = null)
    {
        var day = fajrByDate.ContainsKey(today) ? today : today.AddDays(-1);
        var run = 0;
        while ((from is null || day >= from) && fajrByDate.TryGetValue(day, out var value) && value == 2)
        {
            run++;
            day = day.AddDays(-1);
        }
        return run;
    }
}
