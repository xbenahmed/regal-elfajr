using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.AccountTestHelpers;
using static RegalElfajr.Tests.Support.GroupTestHelpers;

namespace RegalElfajr.Tests.Admin;

public sealed class AdminWritesTests : IAsyncLifetime
{
    private ScopeFixture _fx = null!;

    public async Task InitializeAsync() => _fx = await ScopeFixture.CreateAsync();

    public Task DisposeAsync() { _fx.Dispose(); return Task.CompletedTask; }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string?> Code(HttpResponseMessage r) => (await Json(r)).GetProperty("code").GetString();

    private Task<HttpResponseMessage> Reset(HttpClient c, Guid id) => c.PostAsync($"/api/admin/users/{id}/reset-password", null);

    // ---------- reset ----------

    [Fact]
    public async Task A_group_admin_resets_only_plain_members_of_his_own_groups()
    {
        Assert.Equal(HttpStatusCode.OK, (await Reset(_fx.A, _fx.U1)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Reset(_fx.A, _fx.U2)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Reset(_fx.A, _fx.U4)).StatusCode);
    }

    [Fact]
    public async Task A_group_admin_cannot_reset_an_admin_or_the_super_admin_even_as_a_member()
    {
        await AddMemberAsync(_fx.F, _fx.GroupA, _fx.BId);
        await AddMemberAsync(_fx.F, _fx.GroupA, _fx.SId);
        var admin = await Reset(_fx.A, _fx.BId);
        Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
        Assert.Equal("out_of_scope", await Code(admin));
        Assert.Equal(HttpStatusCode.BadRequest, (await Reset(_fx.A, _fx.SId)).StatusCode);
    }

    [Fact]
    public async Task The_super_admin_resets_plain_users_and_admins_but_not_a_super_admin()
    {
        Assert.Equal(HttpStatusCode.OK, (await Reset(_fx.S, _fx.U4)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Reset(_fx.S, _fx.AId)).StatusCode);
        var self = await Reset(_fx.S, _fx.SId);
        Assert.Equal(HttpStatusCode.BadRequest, self.StatusCode);
        Assert.Equal("super_admin", await Code(self));
    }

    // ---------- groups ----------

    [Fact]
    public async Task Only_the_super_admin_creates_and_edits_groups()
    {
        var body = new { name = "نور", kind = "mosque", place = "أبنوب", codePrefix = "noor", congratsTopN = 10 };
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.PostAsJsonAsync("/api/admin/groups", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.PutAsJsonAsync($"/api/admin/groups/{_fx.GroupA}", new { name = "x1", kind = "other", isActive = true, congratsTopN = 5 })).StatusCode);

        var created = await _fx.S.PostAsJsonAsync("/api/admin/groups", body);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.StartsWith("NOOR-", (await Json(created)).GetProperty("inviteCode").GetString());
        var fallback = await _fx.S.PostAsJsonAsync("/api/admin/groups", new { name = "شلة", kind = "friends", congratsTopN = 10 });
        Assert.StartsWith("FJR-", (await Json(fallback)).GetProperty("inviteCode").GetString());
    }

    [Fact]
    public async Task Group_lists_are_scoped_and_deactivating_removes_the_scope()
    {
        var mine = (await Json(await _fx.A.GetAsync("/api/admin/groups"))).GetProperty("items").EnumerateArray().Select(g => g.GetProperty("name").GetString()).ToList();
        Assert.Equal(["A"], mine); // C is inactive for the admin; B is not his
        var all = (await Json(await _fx.S.GetAsync("/api/admin/groups"))).GetProperty("items").GetArrayLength();
        Assert.Equal(3, all);

        var off = await _fx.S.PutAsJsonAsync($"/api/admin/groups/{_fx.GroupA}", new { name = "Group A", kind = "mosque", isActive = false, congratsTopN = 10 });
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        // His only active group is gone, so he is no longer an admin at all.
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.GetAsync("/api/admin/groups")).StatusCode);
    }

    [Fact]
    public async Task Regenerating_a_code_kills_the_old_one_and_follows_the_scope()
    {
        var (member, _) = await _fx.F.SignedInAsync("joiner@x.com");
        var fresh = await _fx.A.PostAsync($"/api/admin/groups/{_fx.GroupA}/regenerate-code", null);
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        var code = (await Json(fresh)).GetProperty("inviteCode").GetString();
        Assert.NotEqual("TST-AAAAA", code);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync("/api/groups/preview?code=TST-AAAAA")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync("/api/groups/preview?code=" + code)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.PostAsync($"/api/admin/groups/{_fx.GroupB}/regenerate-code", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _fx.S.PostAsync($"/api/admin/groups/{_fx.GroupB}/regenerate-code", null)).StatusCode);
    }

    // ---------- admins ----------

    [Fact]
    public async Task A_group_admin_cannot_touch_the_admins_routes()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.GetAsync("/api/admin/admins")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.PostAsJsonAsync("/api/admin/admins", new { email = "u1@x.com", groupIds = Array.Empty<Guid>() })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.PutAsJsonAsync($"/api/admin/admins/{_fx.BId}/groups", new { groupIds = new[] { _fx.GroupA } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.DeleteAsync($"/api/admin/admins/{_fx.BId}")).StatusCode);
    }

    [Fact]
    public async Task Promote_an_existing_user_then_assign_groups_then_demote_and_the_same_cookie_loses_access()
    {
        using var u4 = _fx.F.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK, (await u4.PostLogin("u4@x.com")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await u4.GetAsync("/api/admin/me")).StatusCode);

        var promoted = await _fx.S.PostAsJsonAsync("/api/admin/admins", new { email = "U4@x.com", groupIds = new[] { _fx.GroupB } });
        Assert.Equal(HttpStatusCode.OK, promoted.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await u4.GetAsync("/api/admin/me")).StatusCode); // same cookie, DB decides

        var moved = await _fx.S.PutAsJsonAsync($"/api/admin/admins/{_fx.U4}/groups", new { groupIds = new[] { _fx.GroupA } });
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _fx.S.PutAsJsonAsync($"/api/admin/admins/{_fx.U4}/groups", new { groupIds = new[] { Guid.NewGuid() } })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _fx.S.DeleteAsync($"/api/admin/admins/{_fx.U4}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await u4.GetAsync("/api/admin/me")).StatusCode);
    }

    [Fact]
    public async Task An_unknown_email_needs_a_name_and_then_gets_a_temporary_password_that_must_change()
    {
        var missing = await _fx.S.PostAsJsonAsync("/api/admin/admins", new { email = "new@x.com", groupIds = new[] { _fx.GroupA } });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("user_not_found", await Code(missing));

        var created = await _fx.S.PostAsJsonAsync("/api/admin/admins", new { email = "new@x.com", displayName = "مشرف جديد", groupIds = new[] { _fx.GroupA } });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var temporary = (await Json(created)).GetProperty("temporaryPassword").GetString()!;

        using var fresh = _fx.F.CreateApiClient();
        var login = await Json(await fresh.PostLogin("new@x.com", temporary));
        Assert.True(login.GetProperty("user").GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task The_super_admin_account_is_protected_and_never_granted()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _fx.S.PostAsJsonAsync("/api/admin/admins", new { email = "s@x.com", groupIds = Array.Empty<Guid>() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _fx.S.PutAsJsonAsync($"/api/admin/admins/{_fx.SId}/groups", new { groupIds = Array.Empty<Guid>() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _fx.S.DeleteAsync($"/api/admin/admins/{_fx.SId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _fx.S.PutAsJsonAsync($"/api/admin/admins/{_fx.U1}/groups", new { groupIds = Array.Empty<Guid>() })).StatusCode);
    }
}
