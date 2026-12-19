using Microsoft.AspNetCore.Identity;

namespace RegalElfajr.Api.Domain;

public class AppUser : IdentityUser<Guid>
{
    public const int DisplayNameMaxLength = 40;
    public const string DefaultTheme = "light";
    public const int DefaultZikrSize = 21;

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Id of one of the preset avatars, when the user picked one.</summary>
    public string? AvatarKey { get; set; }

    /// <summary>Uploaded avatar, when the user uploaded one.</summary>
    public string? AvatarUrl { get; set; }

    public string? Governorate { get; set; }

    /// <summary>Optional, only to compute prayer times. Never used to verify mosque prayers.</summary>
    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    /// <summary>
    /// Opt-in: false by default; registration sends the user's choice
    /// (its checkbox «اظهر اسمي في لوحة الشرف الشهرية» starts checked).
    /// </summary>
    public bool ShowOnLeaderboard { get; set; }

    /// <summary>Opt-in to receive anonymous encouragement phrases from group members and group admins.</summary>
    public bool AllowEncouragement { get; set; } = true;

    /// <summary>Theme choice synced across the user's devices (<c>light</c>, <c>dark</c>, or <c>system</c>).</summary>
    public string Theme { get; set; } = DefaultTheme;

    /// <summary>Zikr reading size in px (<c>18</c>, <c>21</c>, <c>24</c>, or <c>28</c>), synced across devices.</summary>
    public int ZikrSize { get; set; } = DefaultZikrSize;

    /// <summary>When the user finished onboarding; lets new devices skip the landing screen.</summary>
    public DateTimeOffset? OnboardedAt { get; set; }

    /// <summary>One-way hash of the recovery code shown once after registration.</summary>
    public string? RecoveryCodeHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    /// <summary>When the profile (name, avatar, governorate, habits, goal, leaderboard choice) last changed on any device; last write wins.</summary>
    public DateTimeOffset SettingsUpdatedAt { get; set; }

    /// <summary>Per-user change counter; every written <see cref="DailyLog"/> takes the next value into its Version (the sync cursor).</summary>
    public long SyncVersion { get; set; }

    /// <summary>Set when an admin issued a temporary password; the app forces a password change.</summary>
    public bool MustChangePassword { get; set; }
}
