using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Auth;

/// <summary>Server-side checks of a <see cref="ProfileInput"/> beyond the attribute limits (used by register and profile sync).</summary>
public static class ProfileRules
{
    /// <summary>Trimmed display name, or null when it is not 2–40 characters or has control characters.</summary>
    public static string? CleanName(string? name)
    {
        var trimmed = name?.Trim();
        if (trimmed is null || trimmed.Length < 2 || trimmed.Length > AppUser.DisplayNameMaxLength) return null;
        return trimmed.Any(char.IsControl) ? null : trimmed;
    }

    public static bool IsValidTheme(string? theme) => theme is null or "light" or "dark" or "system";

    public static bool IsValidZikrSize(int? size) => size is null or 18 or 21 or 24 or 28;

    public static bool IsValid(ProfileInput p) =>
        CleanName(p.DisplayName) is not null
        && AvatarKeys.IsValid(p.AvatarKey)
        && (p.Governorate is null || Governorates.Find(p.Governorate) is not null)
        && p.EnabledHabits.All(HabitKeys.IsValid)
        && p.EnabledHabits.Distinct(StringComparer.Ordinal).Count() == p.EnabledHabits.Count
        && p.QuranGoal is >= 1 and <= HabitKeys.MaxQuranPages
        && p.ShowOnLeaderboard is not null
        && IsValidTheme(p.Theme)
        && IsValidZikrSize(p.ZikrSize);
}
