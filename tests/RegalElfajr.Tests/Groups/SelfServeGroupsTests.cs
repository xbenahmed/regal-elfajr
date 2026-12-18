using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.AccountTestHelpers;
using static RegalElfajr.Tests.Support.GroupTestHelpers;

namespace RegalElfajr.Tests.Groups;

public sealed class SelfServeGroupsTests : IDisposable
{
    private readonly ApiFactory _f = new();

    public SelfServeGroupsTests() => _f.EnsureDatabase();

    public void Dispose() => _f.Dispose();

    private static async Task<JsonElement> Json(HttpResponseMessage r) =>
        JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();

    [Fact]
    public async Task Anonymous_cannot_create_a_group()
    {
        using var anon = _f.CreateApiClient();
        var res = await anon.PostAsJsonAsync("/api/groups", new { name = "شلة الفجر", kind = "friends", place = "المعادي" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Signed_in_user_creates_group_and_becomes_scoped_member_and_admin_only_of_it()
    {
        var (creator, creatorId) = await _f.SignedInAsync("creator@x.com");
        var (member, memberId) = await _f.SignedInAsync("member@x.com");
        var (_, outsiderId) = await _f.SignedInAsync("outsider@x.com");
        var otherGroup = await CreateGroupAsync(_f, "أخرى", "OTH-AAAA0");

        var created = await creator.PostAsJsonAsync("/api/groups", new { name = "شلة الفجر", kind = "friends", place = "المعادي" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var dto = await Json(created);
        var groupId = dto.GetProperty("id").GetGuid();
        var code = dto.GetProperty("inviteCode").GetString()!;
        Assert.Equal("شلة الفجر", dto.GetProperty("name").GetString());
        Assert.Equal("friends", dto.GetProperty("kind").GetString());
        Assert.Equal("المعادي", dto.GetProperty("place").GetString());
        Assert.StartsWith("FJR-", code);
        Assert.True(dto.GetProperty("isAdmin").GetBoolean());
        Assert.Equal(1, dto.GetProperty("memberCount").GetInt32());

        // /api/auth/me reflects the Admin role so the client reveals «لوحة الأدمن» immediately.
        var me = await Json(await creator.GetAsync("/api/auth/me"));
        Assert.Contains("Admin", me.GetProperty("user").GetProperty("roles").EnumerateArray().Select(r => r.GetString()));

        // Creator sees only their own group in admin API; otherGroup is out_of_scope.
        var adminGroups = (await Json(await creator.GetAsync("/api/admin/groups"))).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(groupId, Assert.Single(adminGroups).GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PostAsync($"/api/admin/groups/{otherGroup.Id}/regenerate-code", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await creator.PostAsync($"/api/admin/groups/{groupId}/regenerate-code", null)).StatusCode);

        // Fresh code works for joining; creator sees member in admin users, never outsider.
        var regenCode = (await Json(await creator.GetAsync("/api/admin/groups"))).GetProperty("items")[0].GetProperty("inviteCode").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await member.PostAsJsonAsync("/api/groups/join", new { code = regenCode })).StatusCode);

        var users = (await Json(await creator.GetAsync("/api/admin/users"))).GetProperty("items").EnumerateArray()
            .Select(u => u.GetProperty("id").GetGuid()).Order().ToList();
        Assert.Equal(new[] { creatorId, memberId }.Order(), users);
        Assert.DoesNotContain(outsiderId, users);
    }

    [Theory]
    [InlineData("", "friends", null)]
    [InlineData("ا", "friends", null)]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890", "friends", null)]
    [InlineData("أ\nب", "friends", null)]
    [InlineData("شلة", "other", null)]
    [InlineData("شلة", "club", null)]
    [InlineData("شلة", "mosque", "012345678901234567890123456789012345678901234567890123456789012345678901234567890")]
    public async Task Invalid_self_serve_group_inputs_return_400(string name, string kind, string? place)
    {
        var (client, _) = await _f.SignedInAsync("bad@x.com");
        var res = await client.PostAsJsonAsync("/api/groups", new { name, kind, place });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Fourth_created_group_is_rejected_even_if_disabled_and_delete_frees_slot()
    {
        var (client, _) = await _f.SignedInAsync("limit@x.com");
        var (super, superId) = await _f.SignedInAsync("super@x.com");
        await MakeSuperAdminAsync(_f, superId);

        var ids = new List<Guid>();
        foreach (var (name, kind) in new[] { ("مجموعة ١", "friends"), ("مجموعة ٢", "mosque"), ("مجموعة ٣", "area") })
        {
            var r = await client.PostAsJsonAsync("/api/groups", new { name, kind });
            Assert.Equal(HttpStatusCode.Created, r.StatusCode);
            ids.Add((await Json(r)).GetProperty("id").GetGuid());
        }

        var fourth = await client.PostAsJsonAsync("/api/groups", new { name = "مجموعة ٤", kind = "friends" });
        Assert.Equal(HttpStatusCode.BadRequest, fourth.StatusCode);
        Assert.Equal("group_create_limit", (await Json(fourth)).GetProperty("code").GetString());

        // SuperAdmin disabling a group does NOT free a creation slot; hard deleting does.
        Assert.Equal(HttpStatusCode.OK,
            (await super.PutAsJsonAsync($"/api/admin/groups/{ids[0]}", new { name = "مجموعة ١", kind = "friends", isActive = false, congratsTopN = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/groups", new { name = "مجموعة ٤", kind = "friends" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await super.DeleteAsync($"/api/admin/groups/{ids[0]}")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/groups", new { name = "مجموعة بديلة", kind = "friends" })).StatusCode);
    }

    [Fact]
    public async Task Self_serve_create_is_rate_limited_per_user()
    {
        using var f = new ApiFactory(config: new() { ["Security:RateLimits:groups-create:PermitLimit"] = "2" });
        f.EnsureDatabase();
        var (u1, _) = await f.SignedInAsync("rl1@x.com");
        var (u2, _) = await f.SignedInAsync("rl2@x.com");
        u1.DefaultRequestHeaders.Add("X-Test-Remote-Ip", "198.51.100.1");
        u2.DefaultRequestHeaders.Add("X-Test-Remote-Ip", "198.51.100.1");

        Assert.Equal(HttpStatusCode.Created, (await u1.PostAsJsonAsync("/api/groups", new { name = "الأولى", kind = "friends" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await u1.PostAsJsonAsync("/api/groups", new { name = "التانية", kind = "mosque" })).StatusCode);
        var limited = await u1.PostAsJsonAsync("/api/groups", new { name = "التالتة", kind = "area" });
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));

        // Different user behind the same IP gets their own bucket.
        Assert.Equal(HttpStatusCode.Created, (await u2.PostAsJsonAsync("/api/groups", new { name = "أخرى", kind = "friends" })).StatusCode);
    }

    [Fact]
    public async Task Sole_admin_leaving_or_deleting_account_preserves_group_and_revokes_role_and_stamp()
    {
        var (creator, creatorId) = await _f.SignedInAsync("sole@x.com");
        var (_, replacementId) = await _f.SignedInAsync("next@x.com");
        var (super, superId) = await _f.SignedInAsync("super-sole@x.com");
        await MakeSuperAdminAsync(_f, superId);

        var created = await creator.PostAsJsonAsync("/api/groups", new { name = "مسجد النور", kind = "mosque" });
        var groupId = (await Json(created)).GetProperty("id").GetGuid();

        string? stampBefore;
        using (var scope = _f.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var u = await um.FindByIdAsync(creatorId.ToString());
            stampBefore = u!.SecurityStamp;
        }

        // Creator leaves their only managed group -> group stays, admin role & stamp revoked, next admin request is 403.
        Assert.Equal(HttpStatusCode.NoContent, (await creator.DeleteAsync($"/api/groups/{groupId}/membership")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.GetAsync("/api/admin/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.GetAsync("/api/admin/groups")).StatusCode);

        using (var scope = _f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var um = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            Assert.True(await db.Groups.AnyAsync(g => g.Id == groupId && g.IsActive));
            Assert.False(await db.GroupAdmins.AnyAsync(a => a.GroupId == groupId));
            var u = await um.FindByIdAsync(creatorId.ToString());
            Assert.False(await um.IsInRoleAsync(u!, AppRoles.Admin));
            Assert.NotEqual(stampBefore, u!.SecurityStamp);
        }

        // SuperAdmin can assign a replacement admin to the surviving group.
        Assert.Equal(HttpStatusCode.OK,
            (await super.PostAsJsonAsync("/api/admin/admins", new { email = "next@x.com", groupIds = new[] { groupId } })).StatusCode);

        // If the sole admin deletes their account instead, the group still survives with CreatedById = null.
        var (deleter, _) = await _f.SignedInAsync("deleter@x.com");
        var delGroupRes = await deleter.PostAsJsonAsync("/api/groups", new { name = "شلة باقية", kind = "friends" });
        var delGroupId = (await Json(delGroupRes)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await deleter.PostAsJsonAsync("/api/auth/delete-account", new { password = Password })).StatusCode);

        using (var scope = _f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var g = await db.Groups.SingleAsync(x => x.Id == delGroupId);
            Assert.True(g.IsActive);
            Assert.Null(g.CreatedById);
            Assert.False(await db.GroupAdmins.AnyAsync(a => a.GroupId == delGroupId));
        }
    }

    [Fact]
    public async Task Self_serve_admin_messages_only_own_group_and_keeps_per_user_rate_limit()
    {
        using var f = new ApiFactory(config: new() { ["Security:RateLimits:admin-messages:PermitLimit"] = "4" });
        f.EnsureDatabase();
        var (creator, _) = await f.SignedInAsync("msgcreator@x.com");
        var (member, memberId) = await f.SignedInAsync("msgmember@x.com");
        var (_, outsiderId) = await f.SignedInAsync("msgout@x.com");
        var otherGroup = await CreateGroupAsync(f, "أخرى", "OTH-BBBB0");

        var created = await Json(await creator.PostAsJsonAsync("/api/groups", new { name = "شلة", kind = "friends" }));
        var groupId = created.GetProperty("id").GetGuid();
        var code = created.GetProperty("inviteCode").GetString()!;
        await member.PostAsJsonAsync("/api/groups/join", new { code });

        // Broadcast, other group, and outsider user are all 403 out_of_scope (3 calls against limit 4).
        Assert.Equal(HttpStatusCode.Forbidden,
            (await creator.PostAsJsonAsync("/api/admin/messages", new { target = "all", kind = "admin", body = "hi" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await creator.PostAsJsonAsync("/api/admin/messages", new { target = "group", groupId = otherGroup.Id, kind = "admin", body = "hi" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await creator.PostAsJsonAsync("/api/admin/messages", new { target = "users", userIds = new[] { outsiderId }, kind = "admin", body = "hi" })).StatusCode);

        // Sending to own group member succeeds (4th permit), 5th call hits per-user admin-messages rate limit (429).
        Assert.Equal(HttpStatusCode.Created,
            (await creator.PostAsJsonAsync("/api/admin/messages", new { target = "users", userIds = new[] { memberId }, kind = "encouragement", body = "شد حيلك" })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await creator.PostAsJsonAsync("/api/admin/messages", new { target = "group", groupId, kind = "admin", body = "تاني" })).StatusCode);
    }
}
