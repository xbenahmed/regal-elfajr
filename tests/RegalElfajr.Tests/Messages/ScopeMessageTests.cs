using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Tests.Admin;

namespace RegalElfajr.Tests.Messages;

public sealed class ScopeMessageTests : IAsyncLifetime
{
    private ScopeFixture _fx = null!;

    public async Task InitializeAsync() => _fx = await ScopeFixture.CreateAsync();

    public Task DisposeAsync() { _fx.Dispose(); return Task.CompletedTask; }

    private async Task<int> Stored()
    {
        using var scope = _fx.F.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Messages.CountAsync();
    }

    private static object Users(params Guid[] ids) => new { target = "users", userIds = ids, kind = "admin", body = "السلام عليكم" };

    private static object Group(Guid id) => new { target = "group", groupId = id, kind = "admin", body = "رسالة" };

    [Fact]
    public async Task Admin_a_may_message_his_own_member_but_never_an_outsider_and_nothing_is_stored_on_refusal()
    {
        // Free-text admin messages are SuperAdmin-only under the encouragement-only privacy policy.
        foreach (var ids in new[] { new[] { _fx.U1 }, new[] { _fx.U2 }, new[] { _fx.U1, _fx.U2 }, new[] { _fx.U4 }, new[] { _fx.SId } })
            Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.PostAsJsonAsync("/api/admin/messages", Users(ids))).StatusCode);
        Assert.Equal(0, await Stored());
    }

    [Fact]
    public async Task Group_messages_follow_the_scope()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.PostAsJsonAsync("/api/admin/messages", Group(_fx.GroupA))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.PostAsJsonAsync("/api/admin/messages", Group(_fx.GroupB))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.PostAsJsonAsync("/api/admin/messages", Group(_fx.GroupC))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.PostAsJsonAsync("/api/admin/messages", new { target = "all", kind = "admin", body = "x" })).StatusCode);
        Assert.Equal(0, await Stored());
    }

    [Fact]
    public async Task The_super_admin_may_broadcast_and_message_any_group()
    {
        Assert.Equal(HttpStatusCode.Created, (await _fx.S.PostAsJsonAsync("/api/admin/messages", new { target = "all", kind = "admin", body = "للجميع" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await _fx.S.PostAsJsonAsync("/api/admin/messages", Group(_fx.GroupB))).StatusCode);
        Assert.Equal(2, await Stored());
    }

    [Fact]
    public async Task The_sent_list_shows_own_and_own_groups_messages_never_another_groups()
    {
        await _fx.S.PostAsJsonAsync("/api/admin/messages", Group(_fx.GroupA));
        await _fx.S.PostAsJsonAsync("/api/admin/messages", Group(_fx.GroupB));
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.GetAsync("/api/admin/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.A.GetAsync($"/api/admin/messages?groupId={_fx.GroupB}")).StatusCode);
        var list = JsonDocument.Parse(await (await _fx.S.GetAsync($"/api/admin/messages?groupId={_fx.GroupA}")).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        Assert.Equal("A", list.GetProperty("items")[0].GetProperty("groupName").GetString());
    }

    [Fact]
    public async Task Invalid_bodies_and_too_many_recipients_are_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _fx.S.PostAsJsonAsync("/api/admin/messages", new { target = "users", userIds = new[] { _fx.U1 }, kind = "admin", body = new string('ا', 501) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _fx.S.PostAsJsonAsync("/api/admin/messages", new { target = "users", userIds = new[] { _fx.U1 }, kind = "admin", body = "   " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _fx.S.PostAsJsonAsync("/api/admin/messages", new { target = "users", userIds = Enumerable.Range(0, 501).Select(_ => Guid.NewGuid()), kind = "admin", body = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _fx.S.PostAsJsonAsync("/api/admin/messages", new { target = "users", userIds = Array.Empty<Guid>(), kind = "admin", body = "x" })).StatusCode);
        Assert.Equal(0, await Stored());
    }

    [Fact]
    public async Task Plain_users_and_anonymous_cannot_send()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _fx.Plain.PostAsJsonAsync("/api/admin/messages", Users(_fx.U1))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _fx.Anonymous.PostAsJsonAsync("/api/admin/messages", Users(_fx.U1))).StatusCode);
    }
}
