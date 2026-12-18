using System.Text.Json.Serialization;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Hijri month metadata returned in every ranking response.</summary>
public sealed class MonthDto
{
    /// <summary>Hijri year (e.g. 1448).</summary>
    public int Hy { get; init; }

    /// <summary>Hijri month (1 to 12).</summary>
    public int Hm { get; init; }

    /// <summary>First Gregorian day of the month.</summary>
    public DateOnly From { get; init; }

    /// <summary>Last Gregorian day of the month.</summary>
    public DateOnly To { get; init; }

    /// <summary>Month lifecycle status: <c>live</c>, <c>closing</c>, or <c>final</c>.</summary>
    public string Status { get; init; } = string.Empty;

    /// <summary>UTC timestamp when the month becomes eligible for finalization (00:30 Cairo on To + 2).</summary>
    public DateTimeOffset FinalizesAt { get; init; }

    /// <summary>UTC timestamp when the snapshot was written, or null while live/closing.</summary>
    public DateTimeOffset? FinalizedAt { get; init; }
}

/// <summary>Group identity attached to a group leaderboard.</summary>
public sealed class BoardGroupDto
{
    /// <summary>Group id.</summary>
    public Guid Id { get; init; }

    /// <summary>Group name.</summary>
    public string Name { get; init; } = string.Empty;
}

/// <summary>One public row on a leaderboard. Never carries userId, points, streak, or email.</summary>
public sealed class LeaderboardItemDto
{
    /// <summary>1-based competition rank.</summary>
    public int Rank { get; init; }

    /// <summary>Display name, or null when the user opted out of showing their name (unless <see cref="IsMe"/>).</summary>
    public string? DisplayName { get; init; }

    /// <summary>Preset avatar key, or null when hidden (unless <see cref="IsMe"/>).</summary>
    public string? AvatarKey { get; init; }

    /// <summary>Fajr-in-the-mosque days in the month (or since joining for group boards).</summary>
    public int FajrMosqueDays { get; init; }

    /// <summary>True when this row belongs to the authenticated caller.</summary>
    public bool IsMe { get; init; }

    /// <summary>Short-lived opaque token scoped to (group, month, user) for anonymous encouragement. Null on global boards and self row.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RecipientToken { get; init; }
}

/// <summary>The authenticated caller's standing in the requested board.</summary>
public sealed class MyStandingDto
{
    /// <summary>1-based competition rank.</summary>
    public int Rank { get; init; }

    /// <summary>Fajr-in-the-mosque days.</summary>
    public int FajrMosqueDays { get; init; }

    /// <summary>Total points for the month (or since joining on group boards).</summary>
    public int Points { get; init; }

    /// <summary>Longest consecutive Fajr-in-the-mosque streak inside the month.</summary>
    public int LongestStreak { get; init; }

    /// <summary>True when the user hides their name from public boards.</summary>
    public bool Hidden { get; init; }
}

/// <summary>Response of <c>GET /api/leaderboard</c> and <c>GET /api/groups/{id}/leaderboard</c>.</summary>
public sealed class LeaderboardDto
{
    /// <summary>Month metadata.</summary>
    public MonthDto Month { get; init; } = new();

    /// <summary>Scope: <c>global</c> or <c>group</c>.</summary>
    public string Scope { get; init; } = string.Empty;

    /// <summary>Group metadata for group boards; null for global.</summary>
    public BoardGroupDto? Group { get; init; }

    /// <summary>Configured cutoff (100 for global, <c>CongratsTopN</c> for groups).</summary>
    public int TopN { get; init; }

    /// <summary>Total users with at least one Fajr-in-the-mosque day on this board.</summary>
    public int RankedCount { get; init; }

    /// <summary>Current active member count for group boards; null for global.</summary>
    public int? MemberCount { get; init; }

    /// <summary>Top rows (with ties at <see cref="TopN"/>, capped at 200).</summary>
    public List<LeaderboardItemDto> Items { get; init; } = [];

    /// <summary>Caller's standing, or null when unranked (0 mosque days).</summary>
    public MyStandingDto? Me { get; init; }
}

/// <summary>Caller's global standing summary in <see cref="MyRanksDto"/>.</summary>
public sealed class MyGlobalRankDto
{
    /// <summary>1-based global competition rank.</summary>
    public int Rank { get; init; }

    /// <summary>Fajr-in-the-mosque days.</summary>
    public int FajrMosqueDays { get; init; }
}

/// <summary>Caller's standing in one active group.</summary>
public sealed class MyGroupRankDto
{
    /// <summary>Group id.</summary>
    public Guid GroupId { get; init; }

    /// <summary>1-based rank in the group, or null when unranked.</summary>
    public int? Rank { get; init; }

    /// <summary>Current active member count.</summary>
    public int MemberCount { get; init; }

    /// <summary>Fajr-in-the-mosque days since <c>max(from, JoinedOn)</c>.</summary>
    public int FajrMosqueDays { get; init; }
}

/// <summary>Congratulation summary for the caller's latest finalized qualifying rank.</summary>
public sealed class HonorDto
{
    /// <summary>Hijri year of the honored month.</summary>
    public int Hy { get; init; }

    /// <summary>Hijri month of the honored month.</summary>
    public int Hm { get; init; }

    /// <summary>Kind: <c>global</c> or <c>group</c>.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Group name when <see cref="Kind"/> is <c>group</c>; null for global.</summary>
    public string? GroupName { get; init; }

    /// <summary>1-based rank achieved.</summary>
    public int Rank { get; init; }

    /// <summary>Fajr-in-the-mosque days achieved.</summary>
    public int FajrMosqueDays { get; init; }

    /// <summary>UTC timestamp when the congratulation message was sent.</summary>
    public DateTimeOffset SentAt { get; init; }
}

/// <summary>Response of <c>GET /api/leaderboard/me</c>.</summary>
public sealed class MyRanksDto
{
    /// <summary>Month metadata.</summary>
    public MonthDto Month { get; init; } = new();

    /// <summary>True when the user hides their name from public boards.</summary>
    public bool Hidden { get; init; }

    /// <summary>Global standing, or null when unranked.</summary>
    public MyGlobalRankDto? Global { get; init; }

    /// <summary>Standings across the caller's active groups.</summary>
    public List<MyGroupRankDto> Groups { get; init; } = [];

    /// <summary>Latest sent congratulation for the last finalized month (global preferred), or null.</summary>
    public HonorDto? Honor { get; init; }
}
