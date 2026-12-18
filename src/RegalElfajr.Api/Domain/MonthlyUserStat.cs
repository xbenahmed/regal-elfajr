namespace RegalElfajr.Api.Domain;

/// <summary>
/// Compact per-(HijriYear, HijriMonth, UserId) ranking aggregate (1 row per user per month vs ~150 raw DailyLog rows).
/// Updated incrementally from raw DailyLog on sync (LWW-safe) and rebuilt nightly + before monthly finalization.
/// </summary>
public class MonthlyUserStat
{
    public int HijriYear { get; set; }

    public int HijriMonth { get; set; }

    public Guid UserId { get; set; }

    public int FajrMosqueDays { get; set; }

    public int Points { get; set; }

    public int LongestStreak { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
