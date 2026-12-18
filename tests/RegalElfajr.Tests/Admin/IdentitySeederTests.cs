using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.AccountTestHelpers;

namespace RegalElfajr.Tests.Admin;

public sealed class IdentitySeederTests
{
    private static ApiFactory Factory(string? email = null, string? password = null, string? name = null)
    {
        var config = new Dictionary<string, string?> { ["SuperAdmin:Email"] = email, ["SuperAdmin:Password"] = password, ["SuperAdmin:DisplayName"] = name };
        var factory = new ApiFactory(config: config);
        factory.EnsureDatabase();
        return factory;
    }

    private static async Task<(int Users, List<string> Roles)> Counts(ApiFactory f)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.Users.CountAsync(), await db.Roles.Select(r => r.Name!).ToListAsync());
    }

    [Fact]
    public async Task Without_config_the_roles_exist_and_there_are_no_users()
    {
        using var f = Factory();
        await IdentitySeeder.SeedAsync(f.Services, default);
        var (users, roles) = await Counts(f);
        Assert.Equal(0, users);
        Assert.Equal(AppRoles.All.Order(), roles.Order());
    }

    [Fact]
    public async Task With_email_and_password_the_super_admin_is_created_and_can_log_in()
    {
        using var f = Factory(" Root@Example.com ", "seed-pass-1", "الأدمن");
        await IdentitySeeder.SeedAsync(f.Services, default);

        using (var scope = f.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByEmailAsync("root@example.com"))!;
            Assert.Equal("الأدمن", user.DisplayName);
            Assert.Equal("av1", user.AvatarKey);
            Assert.False(user.ShowOnLeaderboard);
            Assert.False(user.MustChangePassword);
            Assert.True(await users.IsInRoleAsync(user, AppRoles.SuperAdmin));
        }
        using var client = f.CreateApiClient();
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostLogin("root@example.com", "seed-pass-1")).StatusCode);
    }

    [Fact]
    public async Task Running_twice_changes_nothing_and_never_resets_the_password()
    {
        using var f = Factory("root@example.com", "seed-pass-1");
        await IdentitySeeder.SeedAsync(f.Services, default);

        using (var scope = f.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByEmailAsync("root@example.com"))!;
            Assert.True((await users.ChangePasswordAsync(user, "seed-pass-1", "changed-pass-2")).Succeeded);
        }

        // Re-running the seeder with the original SuperAdmin:Password must never overwrite the changed password.
        await IdentitySeeder.SeedAsync(f.Services, default);
        Assert.Equal(1, (await Counts(f)).Users);

        using var client = f.CreateApiClient();
        Assert.Equal(System.Net.HttpStatusCode.OK, (await client.PostLogin("root@example.com", "changed-pass-2")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await client.PostLogin("root@example.com", "seed-pass-1")).StatusCode);
    }

    [Fact]
    public async Task An_existing_user_with_that_email_is_promoted_without_touching_his_password()
    {
        using var f = Factory("me@example.com", "ignored-pass-9");
        using var client = f.CreateApiClient();
        await client.RegisterAsync("me@example.com", "my-own-pass-1");

        await IdentitySeeder.SeedAsync(f.Services, default);

        using var scope = f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = (await users.FindByEmailAsync("me@example.com"))!;
        Assert.True(await users.IsInRoleAsync(user, AppRoles.SuperAdmin));
        Assert.True(await users.CheckPasswordAsync(user, "my-own-pass-1"));
        Assert.Equal("أحمد", user.DisplayName);
    }

    [Fact]
    public async Task An_email_without_a_password_creates_nobody_and_does_not_throw()
    {
        using var f = Factory("root@example.com", null);
        await IdentitySeeder.SeedAsync(f.Services, default);
        Assert.Equal(0, (await Counts(f)).Users);
    }

    [Fact]
    public async Task A_too_short_password_creates_nobody_and_does_not_throw()
    {
        using var f = Factory("root@example.com", "short");
        await IdentitySeeder.SeedAsync(f.Services, default);
        Assert.Equal(0, (await Counts(f)).Users);
    }

    [Fact]
    public async Task Startup_in_the_Testing_environment_seeds_nothing()
    {
        using var f = Factory("root@example.com", "seed-pass-1");
        _ = f.Services; // the host started
        Assert.Equal(0, (await Counts(f)).Users);
    }
}
