namespace RegalElfajr.Api.Domain;

/// <summary>
/// Header for a finalized Hijri month's rankings. Its primary key <c>(HijriYear, HijriMonth)</c> guarantees
/// finalization runs at most once; stored rows never change after <see cref="FinalizedAt"/>.
/// </summary>
public class RankingMonth
{
    public int HijriYear { get; set; }

    public int HijriMonth { get; set; }

    public DateOnly FromDate { get; set; }

    public DateOnly ToDate { get; set; }

    public int HijriOffset { get; set; }

    public DateTimeOffset FinalizedAt { get; set; }

    public int RankedUsers { get; set; }
}

/// <summary>
/// One user's finalized ranking in a Hijri month, globally (<see cref="GroupId"/> = null) or inside one active group.
/// <see cref="CongratsMessageId"/> is a soft reference (no FK) to avoid a second cascade path from AppUser/Group.
/// </summary>
public class MonthlyRanking
{
    public long Id { get; set; }

    public int HijriYear { get; set; }

    public int HijriMonth { get; set; }

    public Guid? GroupId { get; set; }

    public Guid UserId { get; set; }

    public int Rank { get; set; }

    public int FajrMosqueDays { get; set; }

    public int Points { get; set; }

    public int LongestStreak { get; set; }

    public DateTimeOffset? CongratsSentAt { get; set; }

    public long? CongratsMessageId { get; set; }
}
