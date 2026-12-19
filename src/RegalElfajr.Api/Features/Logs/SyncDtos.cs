using System.ComponentModel.DataAnnotations;
using RegalElfajr.Api.Features.Auth;

namespace RegalElfajr.Api.Features.Logs;

/// <summary>
/// Body of <c>POST /api/sync</c>: pushes the device's changed logs (and the profile when it is dirty)
/// and asks for rows changed since <see cref="Cursor"/>.
/// </summary>
public sealed class SyncRequest
{
    /// <summary>Server cursor from the last response (a per-user counter as a string), or null for a first sync.</summary>
    [StringLength(20)]
    public string? Cursor { get; init; }

    /// <summary>IANA time zone of the device, used for the log date window. Invalid values fall back to Africa/Cairo.</summary>
    [StringLength(64)]
    public string? TimeZone { get; init; }

    /// <summary>Profile changes to push, or null when the profile is not dirty.</summary>
    public ProfileUpdate? Profile { get; init; }

    /// <summary>Changed logs to push. At most 500 per request.</summary>
    [Required]
    [MaxLength(500)]
    public List<SyncLogDto> Logs { get; init; } = [];
}

/// <summary>
/// Profile changes pushed with a sync: the same fields as <see cref="RegalElfajr.Api.Features.Auth.ProfileInput"/>
/// plus the device's <c>UpdatedAt</c> for last-write-wins.
/// </summary>
public sealed class ProfileUpdate
{
    /// <summary>Display name, 2 to 40 characters after trimming, no control characters.</summary>
    [Required]
    [StringLength(40, MinimumLength = 2)]
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Preset avatar id: <c>av1</c> to <c>av5</c>.</summary>
    [Required]
    [StringLength(8)]
    public string AvatarKey { get; init; } = string.Empty;

    /// <summary>Governorate id from <c>Governorates</c>, or null in location mode.</summary>
    [StringLength(64)]
    public string? Governorate { get; init; }

    /// <summary>
    /// Enabled habit keys. At most 11 entries. Each element is one of the 11 PRD §8 habit keys
    /// (checked in the service, not by attributes).
    /// </summary>
    [Required]
    [MaxLength(11)]
    public List<string> EnabledHabits { get; init; } = [];

    /// <summary>Daily Quran goal in pages, 1 to 604.</summary>
    [Range(1, 604)]
    public int QuranGoal { get; init; }

    /// <summary>Leaderboard opt-in. Required, no silent default.</summary>
    [Required]
    public bool? ShowOnLeaderboard { get; init; }

    /// <summary>Theme choice: <c>light</c>, <c>dark</c>, or <c>system</c>. Null leaves the saved value unchanged.</summary>
    [StringLength(16)]
    public string? Theme { get; init; }

    /// <summary>Whether the user accepts anonymous encouragement phrases. Null leaves the saved value unchanged.</summary>
    public bool? AllowEncouragement { get; init; }

    /// <summary>Zikr reading size: <c>18</c>, <c>21</c>, <c>24</c>, or <c>28</c>. Null leaves the saved value unchanged.</summary>
    [Range(18, 28)]
    public int? ZikrSize { get; init; }

    /// <summary>When onboarding finished on the device (UTC).</summary>
    public DateTimeOffset? OnboardedAt { get; init; }

    /// <summary>When the device last changed the profile (UTC), compared with the server's profile timestamp.</summary>
    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>One daily log row, sent by the device and returned by the server.</summary>
public sealed class SyncLogDto
{
    /// <summary>Local calendar date, <c>yyyy-MM-dd</c>.</summary>
    [Required]
    [StringLength(10)]
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}$")]
    public string Date { get; init; } = string.Empty;

    /// <summary>Habit key, one of the 11 PRD §8 keys.</summary>
    [Required]
    [StringLength(16)]
    public string HabitKey { get; init; } = string.Empty;

    /// <summary>Logged value: prayers 0 to 2, <c>quran</c> 0 to 604, the rest 0 to 1.</summary>
    [Range(0, 604)]
    public int Value { get; init; }

    /// <summary>When the row was last edited on the device (UTC). Used for last-write-wins.</summary>
    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>Response of <c>POST /api/sync</c>.</summary>
public sealed class SyncResponse
{
    /// <summary>New cursor to send with the next sync.</summary>
    public string Cursor { get; init; } = string.Empty;

    /// <summary>True when more rows are waiting: call sync again with the new cursor.</summary>
    public bool HasMore { get; init; }

    /// <summary>True when the pushed profile was invalid and was not applied. The logs still applied.</summary>
    public bool ProfileRejected { get; init; }

    /// <summary>The server profile, always sent.</summary>
    public ProfileDto? Profile { get; init; }

    /// <summary>App-wide Hijri offset (−1, 0, or 1), applied on every signed-in device.</summary>
    public int HijriOffset { get; init; }

    /// <summary>Rows changed since the cursor, plus the server row for each pushed key that lost last-write-wins.</summary>
    public List<SyncLogDto> Logs { get; init; } = [];

    /// <summary>Pushed logs that were not stored, with the reason.</summary>
    public List<RejectedLogDto> Rejected { get; init; } = [];
}

/// <summary>A pushed log that the server did not store.</summary>
public sealed class RejectedLogDto
{
    /// <summary>Local calendar date of the rejected log, <c>yyyy-MM-dd</c>.</summary>
    public string Date { get; init; } = string.Empty;

    /// <summary>Habit key of the rejected log.</summary>
    public string HabitKey { get; init; } = string.Empty;

    /// <summary>Why it was rejected: <c>window</c>, <c>habit</c> or <c>value</c>.</summary>
    public string Reason { get; init; } = string.Empty;
}
