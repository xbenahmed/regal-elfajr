using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Domain;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

public sealed class IdentityLockoutTests : IDisposable
{
    private const string Password = "correct-horse-1";
    private readonly ApiFactory _factory = new();
    private readonly IServiceScope _scope;
    private readonly UserManager<AppUser> _users;
    private readonly SignInManager<AppUser> _signIn;

    public IdentityLockoutTests()
    {
        _factory.EnsureDatabase();
        _scope = _factory.Services.CreateScope();
        _users = _scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        _signIn = _scope.ServiceProvider.GetRequiredService<SignInManager<AppUser>>();
    }

    public void Dispose() { _scope.Dispose(); _factory.Dispose(); }

    private async Task<AppUser> NewUser()
    {
        var email = $"u{Guid.NewGuid():N}@example.com";
        var user = new AppUser { UserName = email, Email = email, DisplayName = "T", CreatedAt = DateTimeOffset.UtcNow, LastSeenAt = DateTimeOffset.UtcNow };
        Assert.True((await _users.CreateAsync(user, Password)).Succeeded);
        return user;
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_fifteen_minutes()
    {
        var user = await NewUser();
        for (var i = 0; i < 4; i++)
        {
            var result = await _signIn.CheckPasswordSignInAsync(user, "wrong", lockoutOnFailure: true);
            Assert.False(result.IsLockedOut);
            Assert.False(result.Succeeded);
        }

        Assert.True((await _signIn.CheckPasswordSignInAsync(user, "wrong", lockoutOnFailure: true)).IsLockedOut);
        // Even the right password is refused while locked.
        Assert.True((await _signIn.CheckPasswordSignInAsync(user, Password, lockoutOnFailure: true)).IsLockedOut);

        var end = (await _users.GetLockoutEndDateAsync(user))!.Value;
        Assert.InRange((end - DateTimeOffset.UtcNow).TotalMinutes, 14, 16);
    }

    [Fact]
    public async Task A_success_resets_the_failure_count()
    {
        var user = await NewUser();
        for (var i = 0; i < 3; i++) await _signIn.CheckPasswordSignInAsync(user, "wrong", lockoutOnFailure: true);
        Assert.True((await _signIn.CheckPasswordSignInAsync(user, Password, lockoutOnFailure: true)).Succeeded);
        Assert.Equal(0, await _users.GetAccessFailedCountAsync(user));

        for (var i = 0; i < 4; i++) await _signIn.CheckPasswordSignInAsync(user, "wrong", lockoutOnFailure: true);
        Assert.False(await _users.IsLockedOutAsync(user));
    }

    [Fact]
    public async Task New_users_can_be_locked_out()
    {
        var user = await NewUser();
        Assert.True(await _users.GetLockoutEnabledAsync(user));
    }
}
