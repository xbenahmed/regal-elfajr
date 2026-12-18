using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Features.Admin;

namespace RegalElfajr.Tests.Rankings;

public class AdminRankingsScopeTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Admin_a_is_scoped_to_group_A_only_and_never_sees_global_or_other_groups_or_emails()
    {
        using var fx = await RankingFixture.CreateAsync();

        // Missing groupId -> 403 out_of_scope
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.A.GetAsync("/api/admin/rankings/1448/8")).StatusCode);
        // Group B -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.A.GetAsync($"/api/admin/rankings/1448/8?groupId={fx.GroupB}")).StatusCode);
        // Inactive Group C -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.A.GetAsync($"/api/admin/rankings/1448/8?groupId={fx.GroupC}")).StatusCode);
        // none -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await fx.A.GetAsync("/api/admin/rankings/1448/8?groupId=none")).StatusCode);

        // Group A -> 200: only A's ranked members (u5 real name + hidden:true, u1, u3 today-only 1d), zero emails.
        var res = await fx.A.GetAsync($"/api/admin/rankings/1448/8?groupId={fx.GroupA}");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var raw = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("@", raw, StringComparison.Ordinal);

        var dto = JsonSerializer.Deserialize<AdminRankingDto>(raw, JsonOpts)!;
        Assert.Equal("group", dto.Scope);
        Assert.False(dto.CanSend); // live month
        Assert.Equal([fx.U5, fx.U1, fx.U3], dto.Items.Select(i => i.UserId));
        Assert.Equal("حمزة", dto.Items[0].DisplayName);
        Assert.True(dto.Items[0].Hidden);
        Assert.Equal(1, dto.Items[2].FajrMosqueDays); // u3 clipped at today
    }

    [Fact]
    public async Task Admin_b_sees_group_B_and_SuperAdmin_sees_global_and_group_B()
    {
        using var fx = await RankingFixture.CreateAsync();

        var bRes = await fx.B.GetFromJsonAsync<AdminRankingDto>($"/api/admin/rankings/1448/8?groupId={fx.GroupB}", JsonOpts);
        Assert.Equal([fx.U3, fx.U2], bRes!.Items.Select(i => i.UserId));
        Assert.Equal(4, bRes.Items[0].FajrMosqueDays);

        var sGlobal = await fx.S.GetFromJsonAsync<AdminRankingDto>("/api/admin/rankings/1448/8", JsonOpts);
        Assert.Equal("global", sGlobal!.Scope);
        Assert.Equal(100, sGlobal.TopN);
        Assert.Equal([fx.U5, fx.U1, fx.U3, fx.U2, fx.U4], sGlobal.Items.Select(i => i.UserId));

        var sGroupB = await fx.S.GetFromJsonAsync<AdminRankingDto>($"/api/admin/rankings/1448/8?groupId={fx.GroupB}", JsonOpts);
        Assert.Equal([fx.U3, fx.U2], sGroupB!.Items.Select(i => i.UserId));
    }

    [Fact]
    public async Task Plain_anonymous_and_demoted_admin_lose_access_and_non_superadmin_cannot_set_offset()
    {
        using var fx = await RankingFixture.CreateAsync();

        // Anonymous -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous.GetAsync("/api/admin/rankings/1448/8")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous.PostAsJsonAsync("/api/admin/rankings/1448/7/send-congrats", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = 1 })).StatusCode);

        // Plain user -> 403 on all three
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.Plain.GetAsync("/api/admin/rankings/1448/8")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.Plain.PostAsJsonAsync("/api/admin/rankings/1448/7/send-congrats", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.Plain.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = 1 })).StatusCode);

        // Group admins a and b -> 403 on hijri-offset
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.A.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.B.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = 1 })).StatusCode);

        // Demote admin a (delete GroupAdmin + UserRole Admin) -> same cookie gets 403 immediately
        using (var scope = fx.F.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.GroupAdmins.Where(ga => ga.UserId == fx.AId).ExecuteDeleteAsync();
            await db.UserRoles.Where(ur => ur.UserId == fx.AId).ExecuteDeleteAsync();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.A.GetAsync($"/api/admin/rankings/1448/8?groupId={fx.GroupA}")).StatusCode);
    }
}
