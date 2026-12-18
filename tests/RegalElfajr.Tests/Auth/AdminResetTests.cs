using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.AccountTestHelpers;

namespace RegalElfajr.Tests.Auth;

public sealed class AdminResetTests : IDisposable
{
    private readonly ApiFactory _factory = new(probes: false);
    private readonly HttpClient _client;

    public AdminResetTests()
    {
        _factory.EnsureDatabase();
        _client = _factory.CreateApiClient();
    }

    public void Dispose() { _client.Dispose(); _factory.Dispose(); }

    private async Task<HttpClient> SuperAdminAsync()
    {
        var admin = _factory.CreateApiClient();
        var registered = await admin.RegisterAsync("root@example.com");
        using (var scope = _factory.Services.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            await roles.CreateAsync(new IdentityRole<Guid>("SuperAdmin"));
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            await users.AddToRoleAsync((await users.FindByIdAsync(registered.User.Id.ToString()))!, "SuperAdmin");
        }
        await admin.PostAsJsonAsync("/api/auth/logout", new { });
        Assert.Equal(HttpStatusCode.OK, (await admin.PostLogin("root@example.com")).StatusCode); // new cookie carries the role
        return admin;
    }

    [Fact]
    public async Task Anonymous_is_401_and_a_plain_user_is_403()
    {
        var target = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync($"/api/admin/users/{target}/reset-password", null)).StatusCode);
        await _client.RegisterAsync("plain@example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PostAsync($"/api/admin/users/{target}/reset-password", null)).StatusCode);
    }

    [Fact]
    public async Task An_unknown_id_is_404()
    {
        using var admin = await SuperAdminAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/admin/users/{Guid.NewGuid()}/reset-password", null)).StatusCode);
    }

    [Fact]
    public async Task The_super_admin_issues_a_temporary_password_that_must_be_changed()
    {
        var victim = await _client.RegisterAsync("victim@example.com");
        using var admin = await SuperAdminAsync();

        var response = await admin.PostAsync($"/api/admin/users/{victim.User.Id}/reset-password", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var temporary = (await response.Content.ReadFromJsonAsync<TemporaryPasswordResponse>())!.TemporaryPassword;
        Assert.Equal(12, temporary.Length);

        using var other = _factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.PostLogin("victim@example.com", Password)).StatusCode);
        var login = await other.PostLogin("victim@example.com", temporary);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True((await login.Content.ReadFromJsonAsync<AuthResponse>())!.User.MustChangePassword);

        var change = await other.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = temporary, newPassword = "my-own-pass-1" });
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        var me = await other.GetFromJsonAsync<AuthResponse>("/api/auth/me");
        Assert.False(me!.User.MustChangePassword);
    }
}
