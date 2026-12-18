using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Push;
using static RegalElfajr.Tests.Support.AccountTestHelpers;

namespace RegalElfajr.Tests.Support;

/// <summary>Builders for group, admin and log fixtures. Everything goes through the real API or the DB, never mocks.</summary>
public static class GroupTestHelpers
{
    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById(PushEndpointValidator.DefaultTimeZone);

    /// <summary>Registers through the API and returns the signed-in client and the new user id.</summary>
    public static async Task<(HttpClient Client, Guid Id)> SignedInAsync(this ApiFactory f, string email)
    {
        var client = f.CreateApiClient();
        var registered = await client.RegisterAsync(email);
        return (client, registered.User.Id);
    }

    /// <summary>Grants SuperAdmin in the DB. No re-login: the policies read the DB on every request.</summary>
    public static async Task MakeSuperAdminAsync(ApiFactory f, Guid userId)
    {
        using var scope = f.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roles.RoleExistsAsync(AppRoles.SuperAdmin)) await roles.CreateAsync(new IdentityRole<Guid>(AppRoles.SuperAdmin));
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new InvalidOperationException($"User {userId} not found.");
        if (!await users.IsInRoleAsync(user, AppRoles.SuperAdmin)) await users.AddToRoleAsync(user, AppRoles.SuperAdmin);
    }

    /// <summary>Grants the Admin role and one GroupAdmin row per group.</summary>
    public static async Task MakeAdminAsync(ApiFactory f, Guid userId, params Guid[] groupIds)
    {
        using var scope = f.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roles.RoleExistsAsync(AppRoles.Admin)) await roles.CreateAsync(new IdentityRole<Guid>(AppRoles.Admin));
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new InvalidOperationException($"User {userId} not found.");
        if (!await users.IsInRoleAsync(user, AppRoles.Admin)) await users.AddToRoleAsync(user, AppRoles.Admin);

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var groupId in groupIds)
        {
            if (await db.GroupAdmins.AnyAsync(a => a.GroupId == groupId && a.UserId == userId)) continue;
            db.GroupAdmins.Add(new GroupAdmin { GroupId = groupId, UserId = userId });
        }
        await db.SaveChangesAsync();
    }

    public static async Task<Group> CreateGroupAsync(ApiFactory f, string name, string code, bool active = true)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var group = new Group
        {
            Id = Guid.NewGuid(),
            Name = name,
            Kind = GroupKind.Mosque,
            InviteCode = code,
            IsActive = active,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Groups.Add(group);
        await db.SaveChangesAsync();
        return group;
    }

    /// <summary>Adds (or re-dates) a membership. <c>JoinedAt</c> is the Cairo midnight of <c>JoinedOn</c>.</summary>
    public static async Task AddMemberAsync(ApiFactory f, Guid groupId, Guid userId, DateOnly? joinedOn = null)
    {
        var day = joinedOn ?? Today();
        var joinedAt = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), Cairo));

        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.GroupMembers.FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == userId);
        if (member is null)
        {
            db.GroupMembers.Add(new GroupMember { GroupId = groupId, UserId = userId, JoinedOn = day, JoinedAt = joinedAt });
        }
        else
        {
            member.JoinedOn = day;
            member.JoinedAt = joinedAt;
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Inserts or updates logs like the sync service: bumps <c>SyncVersion</c>, <c>UpdatedAt</c> is 03:00 UTC on the date.</summary>
    public static async Task SeedLogsAsync(ApiFactory f, Guid userId, params (DateOnly Date, string Habit, int Value)[] rows)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId) ?? throw new InvalidOperationException($"User {userId} not found.");

        foreach (var (date, habit, value) in rows)
        {
            var updatedAt = new DateTimeOffset(date.ToDateTime(new TimeOnly(3, 0)), TimeSpan.Zero);
            var log = await db.DailyLogs.FirstOrDefaultAsync(l => l.UserId == userId && l.Date == date && l.HabitKey == habit);
            if (log is null)
            {
                log = new DailyLog { UserId = userId, Date = date, HabitKey = habit };
                db.DailyLogs.Add(log);
            }
            log.Value = value;
            log.UpdatedAt = updatedAt;
            log.Version = ++user.SyncVersion;
        }
        await db.SaveChangesAsync();
    }

    public static DateOnly Today() => EgyptTime.Today(TimeProvider.System);
}
