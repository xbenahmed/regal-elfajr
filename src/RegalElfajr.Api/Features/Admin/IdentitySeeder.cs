using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Auth;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>
/// Creates the roles and the super admin at startup. Idempotent: never changes an existing password or profile,
/// never removes a role, never sets MustChangePassword. Failures are logged without the password.
/// </summary>
public static class IdentitySeeder
{
    public const string DefaultDisplayName = "محمد";

    public static async Task RunAtStartupAsync(WebApplication app)
    {
        try
        {
            await SeedAsync(app.Services, CancellationToken.None);
        }
        catch (Exception e)
        {
            // Most likely the database is not migrated yet.
            app.Logger.LogError(e, "Could not seed roles and the super admin. Did you run `dotnet ef database update`?");
        }
    }

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");
        var roles = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var users = sp.GetRequiredService<UserManager<AppUser>>();
        var options = sp.GetRequiredService<IOptions<SuperAdminOptions>>().Value;
        var time = sp.GetRequiredService<TimeProvider>();

        foreach (var role in AppRoles.All)
        {
            if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole<Guid>(role));
        }

        var email = options.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email)) return;

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            if (string.IsNullOrEmpty(options.Password))
            {
                log.LogWarning("SuperAdmin:Email is set but SuperAdmin:Password is missing, so no super admin was created.");
                return;
            }
            var now = time.GetUtcNow();
            user = new AppUser
            {
                UserName = email,
                Email = email,
                DisplayName = ProfileRules.CleanName(options.DisplayName) ?? DefaultDisplayName,
                AvatarKey = AvatarKeys.All[0],
                ShowOnLeaderboard = false,
                CreatedAt = now,
                LastSeenAt = now,
                SettingsUpdatedAt = now,
            };
            var created = await users.CreateAsync(user, options.Password);
            if (!created.Succeeded)
            {
                // Identity error codes only: never the password.
                log.LogError("Could not create the super admin: {Errors}", string.Join(", ", created.Errors.Select(e => e.Code)));
                return;
            }
            log.LogInformation("Created the super admin account {Email}.", email);
        }

        if (!await users.IsInRoleAsync(user, AppRoles.SuperAdmin))
        {
            await users.AddToRoleAsync(user, AppRoles.SuperAdmin);
            log.LogInformation("Granted SuperAdmin to {Email}.", email);
        }
    }
}
