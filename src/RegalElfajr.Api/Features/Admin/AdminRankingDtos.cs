using System.ComponentModel.DataAnnotations;
using RegalElfajr.Api.Features.Rankings;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>Response of <c>GET /api/admin/rankings/{hy}/{hm}</c>.</summary>
public sealed class AdminRankingDto
{
    /// <summary>Month metadata.</summary>
    public MonthDto Month { get; init; } = new();

    /// <summary>Scope: <c>global</c> or <c>group</c>.</summary>
    public string Scope { get; init; } = string.Empty;

    /// <summary>Group identity for group scope; null for global.</summary>
    public AdminGroupRef? Group { get; init; }

    /// <summary>Configured cutoff (100 for global, <c>CongratsTopN</c> for groups).</summary>
    public int TopN { get; init; }

    /// <summary>Total ranked users in this board.</summary>
    public int RankedCount { get; init; }

    /// <summary>True when the month is final and the caller can send congratulations for this scope.</summary>
    public bool CanSend { get; init; }

    /// <summary>Number of top rows already sent congratulations.</summary>
    public int SentCount { get; init; }

    /// <summary>Number of congratulated top rows whose message has been read.</summary>
    public int ReadCount { get; init; }

    /// <summary>Top rows (with ties at <see cref="TopN"/>, capped at 200).</summary>
    public List<AdminRankingRowDto> Items { get; init; } = [];
}

/// <summary>One row of the admin rankings table. Never carries email.</summary>
public sealed class AdminRankingRowDto
{
    /// <summary>1-based competition rank.</summary>
    public int Rank { get; init; }

    /// <summary>User id.</summary>
    public Guid UserId { get; init; }

    /// <summary>Real display name (admins always see members' names).</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Preset avatar key.</summary>
    public string AvatarKey { get; init; } = string.Empty;

    /// <summary>True when the user hides their name from public boards.</summary>
    public bool Hidden { get; init; }

    /// <summary>Fajr-in-the-mosque days.</summary>
    public int FajrMosqueDays { get; init; }

    /// <summary>Total monthly points.</summary>
    public int Points { get; init; }

    /// <summary>Longest consecutive mosque Fajr streak in the month.</summary>
    public int LongestStreak { get; init; }

    /// <summary>UTC timestamp when the congratulation message was sent, or null.</summary>
    public DateTimeOffset? CongratsSentAt { get; init; }

    /// <summary>True when the recipient has read the congratulation message.</summary>
    public bool Read { get; init; }
}

/// <summary>Body of <c>POST /api/admin/rankings/{hy}/{hm}/send-congrats</c>.</summary>
public sealed class SendCongratsRequest
{
    /// <summary>Group id for group congrats; null for global congrats (SuperAdmin only).</summary>
    public Guid? GroupId { get; init; }
}

/// <summary>Response of <c>POST /api/admin/rankings/{hy}/{hm}/send-congrats</c>.</summary>
public sealed class SendCongratsResponse
{
    /// <summary>Number of new congratulation messages sent.</summary>
    public int Sent { get; init; }

    /// <summary>Number of eligible rows that were already congratulated earlier.</summary>
    public int AlreadySent { get; init; }
}

/// <summary>Body of <c>PUT /api/admin/settings/hijri-offset</c> (SuperAdmin only).</summary>
public sealed class HijriOffsetRequest
{
    /// <summary>Day adjustment applied to Umm al-Qura dates: -1, 0, or 1.</summary>
    [Range(-1, 1)]
    public int Offset { get; init; }
}

/// <summary>Hijri calendar date returned after updating the offset.</summary>
public sealed class HijriTodayDto
{
    /// <summary>Hijri year.</summary>
    public int Year { get; init; }

    /// <summary>Hijri month (1 to 12).</summary>
    public int Month { get; init; }

    /// <summary>Hijri day (1 to 30).</summary>
    public int Day { get; init; }
}

/// <summary>Response of <c>PUT /api/admin/settings/hijri-offset</c>.</summary>
public sealed class HijriOffsetResponse
{
    /// <summary>Stored offset (-1, 0, or 1).</summary>
    public int HijriOffset { get; init; }

    /// <summary>Current Cairo Hijri date with the new offset applied.</summary>
    public HijriTodayDto Today { get; init; } = new();
}
