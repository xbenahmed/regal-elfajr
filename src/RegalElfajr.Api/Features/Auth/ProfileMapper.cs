using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Auth;

/// <summary>Builds the profile the client sees from a user and their habit rows (shared by auth and sync).</summary>
public static class ProfileMapper
{
    public static ProfileDto ToDto(AppUser user, IEnumerable<UserHabit> habits)
    {
        var enabled = habits.Where(h => h.Enabled).ToList();
        var order = HabitKeys.All.ToList();
        return new ProfileDto
        {
            DisplayName = user.DisplayName,
            AvatarKey = user.AvatarKey ?? AvatarKeys.All[0],
            Governorate = user.Governorate,
            EnabledHabits = [.. enabled.Select(h => h.HabitKey).OrderBy(order.IndexOf)],
            QuranGoal = enabled.FirstOrDefault(h => h.HabitKey == HabitKeys.Quran)?.DailyTarget ?? 5,
            ShowOnLeaderboard = user.ShowOnLeaderboard,
            AllowEncouragement = user.AllowEncouragement,
            Theme = user.Theme,
            ZikrSize = user.ZikrSize,
            OnboardedAt = user.OnboardedAt,
            UpdatedAt = user.SettingsUpdatedAt,
        };
    }
}
