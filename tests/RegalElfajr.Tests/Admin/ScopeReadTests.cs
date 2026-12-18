using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using static RegalElfajr.Tests.Support.GroupTestHelpers;

namespace RegalElfajr.Tests.Admin;

/// <summary>The read-isolation matrix: an admin never sees a user, log, count or group outside his scope.</summary>
public sealed class ScopeReadTests : IAsyncLifetime
{
    private ScopeFixture _fx = null!;

    public async Task InitializeAsync() => _fx = await ScopeFixture.CreateAsync();

    public Task DisposeAsync() { _fx.Dispose(); return Task.CompletedTask; }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<List<string>> Names(HttpClient c, string url) =>
        (await Json(await c.GetAsync(url))).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("displayName").GetString()!).ToList();

    private async Task<HttpResponseMessage> Get(HttpClient c, string url) => await c.GetAsync(url);

    private async Task<List<Guid>> UserIds(HttpClient c, string url) =>
        (await Json(await c.GetAsync(url))).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();

    [Fact]
    public async Task Admin_a_lists_only_u1_and_u3_and_u3_shows_only_group_A()
    {
        var json = await Json(await _fx.A.GetAsync("/api/admin/users"));
        var rows = json.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(new[] { _fx.U1, _fx.U3 }.Order(), rows.Select(r => r.GetProperty("id").GetGuid()).Order());
        var u3 = rows.Single(r => r.GetProperty("id").GetGuid() == _fx.U3);
        Assert.Equal(["A"], u3.GetProperty("groups").EnumerateArray().Select(g => g.GetString()!).ToArray());
        Assert.All(rows, r => Assert.Equal(JsonValueKind.Null, r.GetProperty("email").ValueKind));
    }

    [Theory]
    [InlineData("B")] [InlineData("C")] [InlineData("none")]
    public async Task Admin_a_cannot_scope_to_another_group(string which)
    {
        var id = which switch { "B" => _fx.GroupB.ToString(), "C" => _fx.GroupC.ToString(), _ => "none" };
        foreach (var path in new[] { "users", "overview", "inactive" })
        {
            var response = await _fx.A.GetAsync($"/api/admin/{path}?groupId={id}");
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("out_of_scope", (await Json(response)).GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Reports_of_users_outside_the_scope_are_404_and_u3_is_clipped_to_the_join_day()
    {
        foreach (var other in new[] { _fx.U2, _fx.U4, _fx.SId })
            Assert.Equal(HttpStatusCode.NotFound, (await _fx.A.GetAsync($"/api/admin/users/{other}/report")).StatusCode);

        var report = await Json(await _fx.A.GetAsync($"/api/admin/users/{_fx.U3}/report"));
        Assert.Equal(Today().ToString("yyyy-MM-dd"), report.GetProperty("visibleFrom").GetString());
        var dates = report.GetProperty("logs").EnumerateArray().Select(l => l.GetProperty("date").GetString()).ToList();
        Assert.Equal([Today().ToString("yyyy-MM-dd")], dates);
        Assert.Equal(JsonValueKind.Null, report.GetProperty("user").GetProperty("email").ValueKind);
    }

    [Fact]
    public async Task Overview_counts_only_visible_members_and_visible_logs()
    {
        var o = await Json(await _fx.A.GetAsync("/api/admin/overview"));
        Assert.Equal(2, o.GetProperty("totalUsers").GetInt32());          // u1 + u3, not u2/u4
        Assert.Equal(0, o.GetProperty("fajrMosqueToday").GetInt32());     // today everyone logged "home"
        Assert.Equal(2, o.GetProperty("fajrHomeToday").GetInt32());
        Assert.Equal(30, o.GetProperty("series").GetArrayLength());
        // u1 logged mosque on day -5 (visible), u3's day -5 is before he joined A (hidden): exactly one mosque day.
        var day5 = o.GetProperty("series").EnumerateArray().Single(p => p.GetProperty("date").GetString() == Today().AddDays(-5).ToString("yyyy-MM-dd"));
        Assert.Equal(1, day5.GetProperty("fajrMosque").GetInt32());
    }

    [Fact]
    public async Task Inactive_excludes_users_outside_the_scope()
    {
        var ids = await UserIds(_fx.A, "/api/admin/inactive?days=2");
        Assert.DoesNotContain(_fx.U2, ids);
        Assert.DoesNotContain(_fx.U4, ids);
    }

    [Fact]
    public async Task Search_never_finds_outsiders_or_emails_for_a_group_admin()
    {
        // Everyone is named «أحمد»: a search still returns only the two members of A.
        Assert.Equal(2, (await Names(_fx.A, "/api/admin/users?q=" + Uri.EscapeDataString("أحمد"))).Count);
        // Emails are not searchable by a group admin: u1's email matches nothing.
        Assert.Empty(await Names(_fx.A, "/api/admin/users?q=u1%40x.com"));
        // The super admin can.
        Assert.NotEmpty(await Names(_fx.S, "/api/admin/users?q=u1%40x.com"));
    }

    [Fact]
    public async Task Admin_b_sees_u2_and_u3_with_the_older_history()
    {
        var ids = await UserIds(_fx.B, "/api/admin/users");
        Assert.Equal(new[] { _fx.U2, _fx.U3 }.Order(), ids.Order());
        var report = await Json(await _fx.B.GetAsync($"/api/admin/users/{_fx.U3}/report?from={Today().AddDays(-29):yyyy-MM-dd}&to={Today():yyyy-MM-dd}"));
        Assert.Equal(3, report.GetProperty("logs").GetArrayLength()); // days -15, -5, today are all after B's -20 start
        Assert.Equal(Today().AddDays(-20).ToString("yyyy-MM-dd"), report.GetProperty("visibleFrom").GetString());
    }

    [Fact]
    public async Task The_super_admin_sees_everyone_with_emails_and_none_means_ungrouped()
    {
        var all = await Json(await _fx.S.GetAsync("/api/admin/users"));
        Assert.Equal(8, all.GetProperty("total").GetInt32());
        Assert.All(all.GetProperty("items").EnumerateArray(), r => Assert.NotEqual(JsonValueKind.Null, r.GetProperty("email").ValueKind));

        var none = await UserIds(_fx.S, "/api/admin/users?groupId=none");
        Assert.Contains(_fx.U4, none);
        Assert.DoesNotContain(_fx.U1, none);

        var report = await Json(await _fx.S.GetAsync($"/api/admin/users/{_fx.U3}/report?from={Today().AddDays(-29):yyyy-MM-dd}&to={Today():yyyy-MM-dd}"));
        Assert.Equal(JsonValueKind.Null, report.GetProperty("visibleFrom").ValueKind);
        Assert.Equal(3, report.GetProperty("logs").GetArrayLength());
    }

    [Fact]
    public async Task A_member_who_left_disappears_for_the_admin()
    {
        using (var scope = _fx.F.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().GroupMembers.Where(m => m.UserId == _fx.U1).ExecuteDeleteAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await _fx.A.GetAsync($"/api/admin/users/{_fx.U1}/report")).StatusCode);
        Assert.DoesNotContain(_fx.U1, await UserIds(_fx.A, "/api/admin/users"));
    }

    [Fact]
    public async Task A_demoted_admins_same_cookie_gets_403_and_plain_users_and_anonymous_are_refused()
    {
        string[] gets = ["/api/admin/me", "/api/admin/overview", "/api/admin/users", "/api/admin/inactive"];
        foreach (var url in gets)
        {
            Assert.Equal(HttpStatusCode.OK, (await _fx.A.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await _fx.Plain.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await _fx.Anonymous.GetAsync(url)).StatusCode);
        }
        using (var scope = _fx.F.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().GroupAdmins.Where(g => g.UserId == _fx.AId).ExecuteDeleteAsync();
        foreach (var url in gets) Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("from=2026-01-01&to=2026-03-01")]   // span > 31 days
    [InlineData("from=2999-01-01&to=2999-01-02")]   // future
    [InlineData("from=bad&to=worse")]
    public async Task Bad_ranges_are_400(string query)
    {
        var response = await _fx.A.GetAsync("/api/admin/overview?" + query);
        Assert.True(response.StatusCode is HttpStatusCode.BadRequest);
    }
}
