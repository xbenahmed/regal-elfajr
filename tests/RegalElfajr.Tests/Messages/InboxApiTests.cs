using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.GroupTestHelpers;

namespace RegalElfajr.Tests.Messages;

public sealed class InboxApiTests : IDisposable
{
    private readonly ApiFactory _f = new();

    public InboxApiTests() => _f.EnsureDatabase();

    public void Dispose() => _f.Dispose();

    private async Task<long> AddMessage(Guid? to, Guid? group, string body, DateTimeOffset? at = null)
    {
        using var scope = _f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var m = new Message { ToUserId = to, GroupId = group, Kind = MessageKind.Admin, Body = body, CreatedAt = at ?? DateTimeOffset.UtcNow.AddMinutes(1) };
        db.Messages.Add(m);
        await db.SaveChangesAsync();
        return m.Id;
    }

    private static async Task<JsonElement> Inbox(HttpClient c) => JsonDocument.Parse(await (await c.GetAsync("/api/messages")).Content.ReadAsStringAsync()).RootElement.Clone();

    private static string[] Bodies(JsonElement e) => e.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("body").GetString()!).ToArray();

    [Fact]
    public async Task A_member_sees_own_group_and_broadcast_messages_only()
    {
        var (u1, id1) = await _f.SignedInAsync("u1@x.com");
        var (_, id2) = await _f.SignedInAsync("u2@x.com");
        var a = (await CreateGroupAsync(_f, "A", "TST-AAAAA")).Id;
        var b = (await CreateGroupAsync(_f, "B", "TST-BBBBB")).Id;
        await AddMemberAsync(_f, a, id1);
        await AddMemberAsync(_f, b, id2);
        await AddMessage(id1, null, "personal");
        await AddMessage(id2, null, "other-personal");
        await AddMessage(null, a, "group-a");
        await AddMessage(null, b, "group-b");
        await AddMessage(null, null, "broadcast");
        await AddMessage(null, a, "before-join", DateTimeOffset.UtcNow.AddDays(-3));

        Assert.Equal(new[] { "broadcast", "group-a", "personal" }.Order(), Bodies(await Inbox(u1)).Order());

        // Leaving removes the group's messages; personal ones stay.
        await u1.DeleteAsync($"/api/groups/{a}/membership");
        Assert.Equal(new[] { "broadcast", "personal" }.Order(), Bodies(await Inbox(u1)).Order());
    }

    [Fact]
    public async Task Read_marks_drop_unread_and_ignore_other_peoples_messages()
    {
        var (u1, id1) = await _f.SignedInAsync("u1@x.com");
        var (_, id2) = await _f.SignedInAsync("u2@x.com");
        var mine = await AddMessage(id1, null, "mine");
        var theirs = await AddMessage(id2, null, "theirs");

        Assert.Equal(1, (await Inbox(u1)).GetProperty("unread").GetInt32());
        Assert.Equal(HttpStatusCode.NoContent, (await u1.PostAsJsonAsync("/api/messages/read", new { ids = new[] { mine, theirs } })).StatusCode);
        Assert.Equal(0, (await Inbox(u1)).GetProperty("unread").GetInt32());

        using var scope = _f.Services.CreateScope();
        var reads = await scope.ServiceProvider.GetRequiredService<AppDbContext>().MessageReads.ToListAsync();
        Assert.Equal(mine, Assert.Single(reads).MessageId);
    }

    [Fact]
    public async Task Old_messages_are_hidden_and_the_inbox_is_capped_and_newest_first()
    {
        var (u1, id1) = await _f.SignedInAsync("u1@x.com");
        await AddMessage(id1, null, "old", DateTimeOffset.UtcNow.AddDays(-61));
        for (var i = 0; i < 55; i++) await AddMessage(id1, null, "m" + i);
        var bodies = Bodies(await Inbox(u1));
        Assert.Equal(50, bodies.Length);
        Assert.Equal("m54", bodies[0]);
        Assert.DoesNotContain("old", bodies);
    }

    [Fact]
    public async Task Too_many_ids_and_anonymous_are_refused()
    {
        var (u1, _) = await _f.SignedInAsync("u1@x.com");
        Assert.Equal(HttpStatusCode.BadRequest, (await u1.PostAsJsonAsync("/api/messages/read", new { ids = Enumerable.Range(1, 101) })).StatusCode);
        using var anon = _f.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/messages")).StatusCode);
    }
}
