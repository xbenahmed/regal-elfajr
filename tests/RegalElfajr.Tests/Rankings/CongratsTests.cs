using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Messages;
using RegalElfajr.Api.Features.Rankings;
using static RegalElfajr.Tests.Support.RankingTestHelpers;

namespace RegalElfajr.Tests.Rankings;

public class CongratsTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Live_month_rejects_congrats_with_409_not_final()
    {
        using var fx = await RankingFixture.CreateAsync();

        var res = await fx.S.PostAsJsonAsync("/api/admin/rankings/1448/8/send-congrats", new { });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        Assert.Equal("not_final", doc.RootElement.GetProperty("code").GetString());

        using var scope = fx.F.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Messages.CountAsync());
    }

    [Fact]
    public async Task Admin_sends_group_congrats_idempotently_updates_inbox_read_count_and_honor()
    {
        using var fx = await RankingFixture.CreateAsync();
        var enqueued = new List<MessagePushJob>();
        fx.F.Services.GetRequiredService<MessagePushQueue>().Enqueued += job => { lock (enqueued) { enqueued.Add(job); } };

        // Finalize Rajab (1448/7).
        var finalizer = fx.F.Services.GetRequiredService<IRankingFinalizer>();
        Assert.True(await finalizer.EnsureFinalizedAsync(1448, 7));

        // Out-of-scope: admin a with group B or global -> 403, nothing stored.
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.A.PostAsJsonAsync("/api/admin/rankings/1448/7/send-congrats", new { groupId = fx.GroupB })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await fx.A.PostAsJsonAsync("/api/admin/rankings/1448/7/send-congrats", new { })).StatusCode);

        // Send for Group A (u5 rank 1, u1 rank 2).
        var res = await fx.A.PostAsJsonAsync("/api/admin/rankings/1448/7/send-congrats", new { groupId = fx.GroupA });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<SendCongratsResponse>(JsonOpts);
        Assert.Equal(2, body!.Sent);
        Assert.Equal(0, body.AlreadySent);

        // Verify stored messages, ranking rows, Arabic-Indic digits, and zero sacred text leakage.
        var sacredTexts = await LoadSacredTextsAsync();
        using (var scope = fx.F.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var msgs = await db.Messages.AsNoTracking().OrderBy(m => m.Id).ToListAsync();
            Assert.Equal(2, msgs.Count);
            Assert.All(msgs, m =>
            {
                Assert.Equal(MessageKind.Congrats, m.Kind);
                Assert.NotNull(m.ToUserId);
                Assert.Null(m.GroupId);
                Assert.Equal(fx.AId, m.CreatedById);
                Assert.Contains("أوائل «مسجد النور»", m.Body);
                Assert.Contains("١٤٤٨", m.Body);
                foreach (var sacred in sacredTexts)
                {
                    Assert.DoesNotContain(sacred, m.Body);
                }
            });

            var rows = await db.MonthlyRankings.AsNoTracking()
                .Where(r => r.HijriYear == 1448 && r.HijriMonth == 7 && r.GroupId == fx.GroupA)
                .ToListAsync();
            Assert.All(rows, r =>
            {
                Assert.NotNull(r.CongratsSentAt);
                Assert.NotNull(r.CongratsMessageId);
            });
        }

        // Push job enqueued with exact 2 recipient IDs.
        Assert.Single(enqueued);
        Assert.Equal(new[] { fx.U1, fx.U5 }.Order(), enqueued[0].UserIds!.Order());

        // Sending again is idempotent: 0 sent, 2 alreadySent, no new messages.
        var again = await fx.A.PostAsJsonAsync("/api/admin/rankings/1448/7/send-congrats", new { groupId = fx.GroupA });
        var againBody = await again.Content.ReadFromJsonAsync<SendCongratsResponse>(JsonOpts);
        Assert.Equal(0, againBody!.Sent);
        Assert.Equal(2, againBody.AlreadySent);

        // Recipient u1 checks inbox, marks read, checks admin readCount=1 and /api/leaderboard/me honor.
        var inbox = await fx.U1Client.GetFromJsonAsync<InboxResponse>("/api/messages", JsonOpts);
        var congratsMsg = Assert.Single(inbox!.Items);
        Assert.Equal("congrats", congratsMsg.Kind);

        Assert.Equal(HttpStatusCode.NoContent,
            (await fx.U1Client.PostAsJsonAsync("/api/messages/read", new { ids = new[] { congratsMsg.Id } })).StatusCode);

        var adminBoard = await fx.A.GetFromJsonAsync<AdminRankingDto>($"/api/admin/rankings/1448/7?groupId={fx.GroupA}", JsonOpts);
        Assert.Equal(2, adminBoard!.SentCount);
        Assert.Equal(1, adminBoard.ReadCount);
        Assert.Empty(adminBoard.Items); // group admin gets aggregate counts only

        var superBoard = await fx.S.GetFromJsonAsync<AdminRankingDto>($"/api/admin/rankings/1448/7?groupId={fx.GroupA}", JsonOpts);
        Assert.True(superBoard!.Items.Single(i => i.UserId == fx.U1).Read);
        Assert.False(superBoard.Items.Single(i => i.UserId == fx.U5).Read);

        var mine = await fx.U1Client.GetFromJsonAsync<MyRanksDto>("/api/leaderboard/me", JsonOpts);
        Assert.NotNull(mine!.Honor);
        Assert.Equal("group", mine.Honor!.Kind);
        Assert.Equal("مسجد النور", mine.Honor.GroupName);
        Assert.Equal(2, mine.Honor.Rank);
    }

    [Fact]
    public async Task SuperAdmin_sends_global_congrats_including_hidden_u5_and_leaving_member_is_excluded_from_group()
    {
        using var fx = await RankingFixture.CreateAsync();
        Assert.True(await fx.F.Services.GetRequiredService<IRankingFinalizer>().EnsureFinalizedAsync(1448, 7));

        // u1 leaves A after finalization -> Group A only congratulates u5, and SuperAdmin board omits u1 while group admin sees count only.
        await RemoveMemberAsync(fx.F, fx.GroupA, fx.U1);
        var groupBoardBefore = await fx.A.GetFromJsonAsync<AdminRankingDto>($"/api/admin/rankings/1448/7?groupId={fx.GroupA}", JsonOpts);
        Assert.Empty(groupBoardBefore!.Items);
        Assert.Equal(1, groupBoardBefore.RankedCount);
        var superBoardBefore = await fx.S.GetFromJsonAsync<AdminRankingDto>($"/api/admin/rankings/1448/7?groupId={fx.GroupA}", JsonOpts);
        Assert.Single(superBoardBefore!.Items);
        Assert.Equal(fx.U5, superBoardBefore.Items[0].UserId);

        var groupSend = await fx.A.PostAsJsonAsync("/api/admin/rankings/1448/7/send-congrats", new { groupId = fx.GroupA });
        var groupBody = await groupSend.Content.ReadFromJsonAsync<SendCongratsResponse>(JsonOpts);
        Assert.Equal(1, groupBody!.Sent);

        // SuperAdmin sends global congrats to all 5 ranked users (including hidden u5!).
        var globalSend = await fx.S.PostAsJsonAsync("/api/admin/rankings/1448/7/send-congrats", new { });
        var globalBody = await globalSend.Content.ReadFromJsonAsync<SendCongratsResponse>(JsonOpts);
        Assert.Equal(5, globalBody!.Sent);

        // u5 received BOTH group and global congrats; /api/leaderboard/me honor prefers global!
        var u5Inbox = await fx.U5Client.GetFromJsonAsync<InboxResponse>("/api/messages", JsonOpts);
        Assert.Equal(2, u5Inbox!.Items.Count);
        Assert.Contains(u5Inbox.Items, m => m.Body.Contains("أفضل ١٠٠ في «رجال الفجر»"));

        var u5Mine = await fx.U5Client.GetFromJsonAsync<MyRanksDto>("/api/leaderboard/me", JsonOpts);
        Assert.Equal("global", u5Mine!.Honor!.Kind);
        Assert.Null(u5Mine.Honor.GroupName);
        Assert.Equal(1, u5Mine.Honor.Rank);
    }

    private static async Task<string[]> LoadSacredTextsAsync()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "docs", "content", "sacred-texts.json")))
        {
            dir = dir.Parent;
        }
        var json = await File.ReadAllTextAsync(Path.Combine(dir!.FullName, "docs", "content", "sacred-texts.json"));
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("text").GetString()!)
            .ToArray();
    }
}
