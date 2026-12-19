using System.ComponentModel.DataAnnotations;

namespace RegalElfajr.Api.Features.Auth;

/// <summary>
/// Body of <c>POST /api/auth/register</c>: the account's login details plus the profile the
/// device seeds (display name, avatar, email and password only).
/// </summary>
public sealed class RegisterRequest
{
    /// <summary>Login email. Stored trimmed and lowercase; never verified by mail.</summary>
    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; init; } = string.Empty;

    /// <summary>Account password, 8 to 128 characters.</summary>
    [Required]
    [StringLength(128, MinimumLength = 8)]
    public string Password { get; init; } = string.Empty;

    /// <summary>Profile seeded from the device. Its <c>UpdatedAt</c> is not sent here.</summary>
    [Required]
    public ProfileInput Profile { get; init; } = new();
}

/// <summary>
/// Profile fields sent by the client (register and sync). Every string and collection has a limit;
/// the service checks the rest (preset avatar, governorate id, habit keys and values, control characters).
/// </summary>
public sealed class ProfileInput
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

    /// <summary>
    /// Leaderboard opt-in. Required: there is no silent default,
    /// so a missing value is a 400.
    /// </summary>
    [Required]
    public bool? ShowOnLeaderboard { get; init; }

    /// <summary>Theme choice: <c>light</c>, <c>dark</c>, or <c>system</c>. Null defaults to <c>light</c>.</summary>
    [StringLength(16)]
    public string? Theme { get; init; }

    /// <summary>Whether the user accepts anonymous encouragement phrases. Null defaults to true.</summary>
    public bool? AllowEncouragement { get; init; }

    /// <summary>Zikr reading size: <c>18</c>, <c>21</c>, <c>24</c>, or <c>28</c>. Null defaults to 21.</summary>
    [Range(18, 28)]
    public int? ZikrSize { get; init; }

    /// <summary>When onboarding finished on the device (UTC).</summary>
    public DateTimeOffset? OnboardedAt { get; init; }
}

/// <summary>
/// Profile as the server stores it and returns it. <c>UpdatedAt</c> is the server's
/// profile timestamp used for last-write-wins against the device.
/// </summary>
public sealed class ProfileDto
{
    /// <summary>Display name.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Preset avatar id: <c>av1</c> to <c>av5</c>.</summary>
    public string AvatarKey { get; init; } = string.Empty;

    /// <summary>Governorate id, or null in location mode.</summary>
    public string? Governorate { get; init; }

    /// <summary>Enabled habit keys.</summary>
    public List<string> EnabledHabits { get; init; } = [];

    /// <summary>Daily Quran goal in pages.</summary>
    public int QuranGoal { get; init; }

    /// <summary>Leaderboard opt-in.</summary>
    public bool ShowOnLeaderboard { get; init; }

    /// <summary>Whether the user accepts anonymous encouragement phrases.</summary>
    public bool AllowEncouragement { get; init; } = true;

    /// <summary>Saved theme: <c>light</c>, <c>dark</c>, or <c>system</c>.</summary>
    public string Theme { get; init; } = RegalElfajr.Api.Domain.AppUser.DefaultTheme;

    /// <summary>Zikr reading size: <c>18</c>, <c>21</c>, <c>24</c>, or <c>28</c>.</summary>
    public int ZikrSize { get; init; } = RegalElfajr.Api.Domain.AppUser.DefaultZikrSize;

    /// <summary>When the user finished onboarding (UTC), if recorded.</summary>
    public DateTimeOffset? OnboardedAt { get; init; }

    /// <summary>When the server profile last changed (UTC).</summary>
    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>The signed-in user as the client sees it (<c>user</c> in auth responses).</summary>
public sealed class AccountDto
{
    /// <summary>User id.</summary>
    public Guid Id { get; init; }

    /// <summary>Login email.</summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>Identity role names, e.g. <c>SuperAdmin</c>.</summary>
    public List<string> Roles { get; init; } = [];

    /// <summary>True after an admin reset: the client must show the change-password screen.</summary>
    public bool MustChangePassword { get; init; }

    /// <summary>The user's profile.</summary>
    public ProfileDto Profile { get; init; } = new();
}

/// <summary>Body of <c>POST /api/auth/login</c>.</summary>
public sealed class LoginRequest
{
    /// <summary>Login email.</summary>
    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; init; } = string.Empty;

    /// <summary>Account password. No minimum here, so existing accounts can still sign in.</summary>
    [Required]
    [StringLength(128)]
    public string Password { get; init; } = string.Empty;
}

/// <summary>Body of <c>POST /api/auth/logout</c>. Both fields are optional.</summary>
public sealed class LogoutRequest
{
    /// <summary>Push endpoint of this device; unlinked from the user when it is theirs.</summary>
    [StringLength(2048)]
    public string? PushEndpoint { get; init; }
}

/// <summary>Body of <c>POST /api/auth/change-password</c>.</summary>
public sealed class ChangePasswordRequest
{
    /// <summary>The password the user has now.</summary>
    [Required]
    [StringLength(128)]
    public string CurrentPassword { get; init; } = string.Empty;

    /// <summary>The new password, 8 to 128 characters.</summary>
    [Required]
    [StringLength(128, MinimumLength = 8)]
    public string NewPassword { get; init; } = string.Empty;
}

/// <summary>Body of <c>POST /api/auth/recover</c>. Resets the password with the recovery code.</summary>
public sealed class RecoverRequest
{
    /// <summary>Login email.</summary>
    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; init; } = string.Empty;

    /// <summary>Recovery code as typed; normalized on the server (case, spaces, dashes, O/I/L).</summary>
    [Required]
    [StringLength(32)]
    public string RecoveryCode { get; init; } = string.Empty;

    /// <summary>The new password, 8 to 128 characters.</summary>
    [Required]
    [StringLength(128, MinimumLength = 8)]
    public string NewPassword { get; init; } = string.Empty;
}

/// <summary>Body of endpoints that only need the user's password (new recovery code, delete account).</summary>
public sealed class PasswordRequest
{
    /// <summary>The user's current password.</summary>
    [Required]
    [StringLength(128)]
    public string Password { get; init; } = string.Empty;
}

/// <summary>Response of <c>POST /api/auth/recovery-code</c>.</summary>
public sealed class RecoveryCodeResponse
{
    /// <summary>New recovery code, shown to the user once. Format <c>FJR-XXXX-XXXX</c>.</summary>
    public string RecoveryCode { get; init; } = string.Empty;
}

/// <summary>Response of register and recover. <c>RecoveryCode</c> is set only in these responses.</summary>
public sealed class AuthResponse
{
    /// <summary>The signed-in user.</summary>
    public AccountDto User { get; init; } = new();

    /// <summary>Recovery code, shown once. Null when the response does not issue one.</summary>
    public string? RecoveryCode { get; init; }
}

/// <summary>Response of <c>POST /api/admin/users/{id}/reset-password</c>.</summary>
public sealed class TemporaryPasswordResponse
{
    /// <summary>Temporary password (12 characters), shown to the admin once.</summary>
    public string TemporaryPassword { get; init; } = string.Empty;
}
