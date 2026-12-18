using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using static RegalElfajr.Tests.Support.GroupTestHelpers;

namespace RegalElfajr.Tests.Support;

/// <summary>Helpers for seeding month logs and leaderboard visibility in ranking tests.</summary>
public static class RankingTestHelpers
{
    /// <summary>Seeds logs relative to a Hijri month start (<paramref name="day"/> is 1-based).</summary>
    public static Task SeedMonthAsync(
        ApiFactory f,
        Guid userId,
        DateOnly from,
        params (int Day, string Habit, int Value)[] rows)
    {
        var dated = rows.Select(r => (from.AddDays(r.Day - 1), r.Habit, r.Value)).ToArray();
        return SeedLogsAsync(f, userId, dated);
    }

    public static async Task SetHiddenAsync(ApiFactory f, Guid userId, bool hidden)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync(u => u.Id == userId);
        user.ShowOnLeaderboard = !hidden;
        await db.SaveChangesAsync();
    }

    public static async Task SetDisplayNameAsync(ApiFactory f, Guid userId, string displayName)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstAsync(u => u.Id == userId);
        user.DisplayName = displayName;
        await db.SaveChangesAsync();
    }

    public static async Task SetQuranGoalAsync(ApiFactory f, Guid userId, int goal)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var habit = await db.UserHabits.FirstOrDefaultAsync(h => h.UserId == userId && h.HabitKey == HabitKeys.Quran);
        if (habit is null)
        {
            db.UserHabits.Add(new UserHabit { UserId = userId, HabitKey = HabitKeys.Quran, Enabled = true, DailyTarget = goal });
        }
        else
        {
            habit.Enabled = true;
            habit.DailyTarget = goal;
        }
        await db.SaveChangesAsync();
    }

    public static async Task RemoveMemberAsync(ApiFactory f, Guid groupId, Guid userId)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.GroupMembers.Where(m => m.GroupId == groupId && m.UserId == userId).ExecuteDeleteAsync();
    }
}
