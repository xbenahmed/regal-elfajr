using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.GroupTestHelpers;

namespace RegalElfajr.Tests.Groups;

public sealed class GroupsApiTests : IDisposable
{
    private readonly ApiFactory _f = new(config: new() { ["Security:RateLimits:groups:PermitLimit"] = "6" });

    public GroupsApiTests() => _f.EnsureDatabase();

    public void Dispose() => _f.Dispose();

    private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();

    private static string[] Names(JsonElement e) => e.EnumerateObject().Select(p => p.Name).Order().ToArray();

    [Fact]
    public async Task Anonymous_gets_401_on_every_route()
    {
        using var anon = _f.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/groups/mine")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/groups/preview?code=A")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/groups/join", new { code = "A" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.DeleteAsync($"/api/groups/{Guid.NewGuid()}/membership")).StatusCode);
    }

    [Fact]
    public async Task Preview_shows_admins_and_unknown_or_inactive_codes_are_404()
    {
        var (client, _) = await _f.SignedInAsync("m@x.com");
        var (_, adminId) = await _f.SignedInAsync("adm@x.com");
        var g = await CreateGroupAsync(_f, "نور", "NOOR-7K2M0");
        await CreateGroupAsync(_f, "off", "OFF-AAAA0", active: false);
        await MakeAdminAsync(_f, adminId, g.Id);

        var ok = await client.GetAsync("/api/groups/preview?code=%20noor-7k2mo");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var body = await Json(ok);
        Assert.Equal("نور", body.GetProperty("name").GetString());
        Assert.False(body.GetProperty("alreadyMember").GetBoolean());
        Assert.Equal(["أحمد"], body.GetProperty("admins").EnumerateArray().Select(x => x.GetString()!).ToArray());
        Assert.Equal(["admins", "alreadyMember", "kind", "memberCount", "name", "place"], Names(body));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/groups/preview?code=NOPE-AAAA0")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/groups/preview?code=OFF-AAAA0")).StatusCode);
    }

    [Fact]
    public async Task Join_is_idempotent_and_stamps_the_cairo_date()
    {
        var (client, userId) = await _f.SignedInAsync("j@x.com");
        var g = await CreateGroupAsync(_f, "G", "GRP-AAAA0");
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/groups/join", new { code = "grp-aaaa0" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/groups/join", new { code = "GRP-AAAA0" })).StatusCode);

        using var scope = _f.Services.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().GroupMembers.Where(m => m.UserId == userId).ToListAsync();
        Assert.Equal(g.Id, Assert.Single(rows).GroupId);
        Assert.Equal(Today(), rows[0].JoinedOn);
    }

    [Fact]
    public async Task The_eleventh_group_is_refused()
    {
        using var f = new ApiFactory();
        f.EnsureDatabase();
        var (client, _) = await f.SignedInAsync("many@x.com");
        for (var i = 0; i < 11; i++) await CreateGroupAsync(f, "G" + i, $"GRP-AAA{"ABCDEFGHJKM"[i]}0");
        var codes = Enumerable.Range(0, 11).Select(i => $"GRP-AAA{"ABCDEFGHJKM"[i]}0").ToList();
        for (var i = 0; i < 10; i++) Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/groups/join", new { code = codes[i] })).StatusCode);
        var eleventh = await client.PostAsJsonAsync("/api/groups/join", new { code = codes[10] });
        Assert.Equal(HttpStatusCode.BadRequest, eleventh.StatusCode);
        Assert.Equal("too_many_groups", (await Json(eleventh)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Mine_gives_aggregates_only_and_leave_removes_the_group()
    {
        var (client, userId) = await _f.SignedInAsync("mine@x.com");
        var (_, other) = await _f.SignedInAsync("other@x.com");
        var g = await CreateGroupAsync(_f, "G", "GRP-AAAA0");
        await CreateGroupAsync(_f, "Off", "OFF-AAAA0", active: false);
        await client.PostAsJsonAsync("/api/groups/join", new { code = "GRP-AAAA0" });
        await AddMemberAsync(_f, g.Id, other);
        await SeedLogsAsync(_f, userId, (Today(), "fajr", 2));
        await SeedLogsAsync(_f, other, (Today(), "fajr", 1));

        var mine = await Json(await client.GetAsync("/api/groups/mine"));
        var item = Assert.Single(mine.GetProperty("items").EnumerateArray().ToList());
        Assert.Equal(2, item.GetProperty("memberCount").GetInt32());
        Assert.Equal(1, item.GetProperty("fajrMosqueToday").GetInt32());
        Assert.Equal(["admins", "fajrMosqueToday", "id", "inviteCode", "isAdmin", "joinedAt", "kind", "memberCount", "name", "place"], Names(item));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/groups/{g.Id}/membership")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/groups/{g.Id}/membership")).StatusCode);
        Assert.Empty((await Json(await client.GetAsync("/api/groups/mine"))).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task The_groups_limiter_answers_429()
    {
        var (client, _) = await _f.SignedInAsync("rl@x.com");
        for (var i = 0; i < 6; i++) await client.GetAsync("/api/groups/preview?code=NOPE-AAAA0");
        var blocked = await client.GetAsync("/api/groups/preview?code=NOPE-AAAA0");
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.Contains("Retry-After"));
    }
}
