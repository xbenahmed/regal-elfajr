using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Features.Rankings;

namespace RegalElfajr.Tests.Rankings;

public class LeaderboardApiTests
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Anonymous_requests_return_401_on_all_three_routes()
    {
        using var fx = await RankingFixture.CreateAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous.GetAsync("/api/leaderboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous.GetAsync("/api/leaderboard/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fx.Anonymous.GetAsync($"/api/groups/{fx.GroupA}/leaderboard")).StatusCode);
    }

    [Fact]
    public async Task Global_board_enforces_privacy_order_and_pins_exact_json_shape()
    {
        using var fx = await RankingFixture.CreateAsync();

        var res = await fx.U1Client.GetAsync("/api/leaderboard");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var raw = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(raw);

        var items = doc.RootElement.GetProperty("items");
        Assert.Equal(5, items.GetArrayLength());

        // Pin exact fields on every item: rank, displayName, avatarKey, fajrMosqueDays, isMe (no userId, points, email, streak).
        string[] expectedItemProps = ["avatarKey", "displayName", "fajrMosqueDays", "isMe", "rank"];
        foreach (var item in items.EnumerateArray())
        {
            var keys = item.EnumerateObject().Select(p => p.Name).Order().ToArray();
            Assert.Equal(expectedItemProps, keys);
        }

        // Hidden u5 seen by u1 has null name/avatar.
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("displayName").ValueKind);
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("avatarKey").ValueKind);
        Assert.False(items[0].GetProperty("isMe").GetBoolean());

        // Pin exact fields on `me`.
        var me = doc.RootElement.GetProperty("me");
        string[] expectedMeProps = ["fajrMosqueDays", "hidden", "longestStreak", "points", "rank"];
        Assert.Equal(expectedMeProps, me.EnumerateObject().Select(p => p.Name).Order().ToArray());
        Assert.Equal(2, me.GetProperty("rank").GetInt32());

        // u5 sees his own name, isMe = true, me.hidden = true.
        var u5Board = await fx.U5Client.GetFromJsonAsync<LeaderboardDto>("/api/leaderboard", JsonOpts);
        Assert.Equal("حمزة", u5Board!.Items[0].DisplayName);
        Assert.True(u5Board.Items[0].IsMe);
        Assert.True(u5Board.Me!.Hidden);

        // u6 has 0 mosque days -> absent and me = null.
        var u6Board = await fx.U6Client.GetFromJsonAsync<LeaderboardDto>("/api/leaderboard", JsonOpts);
        Assert.Null(u6Board!.Me);
    }

    [Fact]
    public async Task Group_boards_cover_members_and_404_for_other_inactive_or_unknown_groups()
    {
        using var fx = await RankingFixture.CreateAsync();

        var boardA = await fx.U1Client.GetFromJsonAsync<LeaderboardDto>($"/api/groups/{fx.GroupA}/leaderboard", JsonOpts);
        Assert.Equal(10, boardA!.TopN);
        Assert.Equal(4, boardA.MemberCount);
        Assert.Equal(3, boardA.RankedCount);
        Assert.Equal([5, 5, 1], boardA.Items.Select(i => i.FajrMosqueDays));

        foreach (var forbiddenId in new[] { fx.GroupB, fx.GroupC, Guid.NewGuid() })
        {
            var res = await fx.U1Client.GetAsync($"/api/groups/{forbiddenId}/leaderboard");
            Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
            using var errDoc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            Assert.Equal("group_not_found", errDoc.RootElement.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Leaving_group_and_toggling_ShowOnLeaderboard_take_effect_on_next_read()
    {
        using var fx = await RankingFixture.CreateAsync();

        // Warm cache via u5 first.
        var initialA = await fx.U5Client.GetFromJsonAsync<LeaderboardDto>($"/api/groups/{fx.GroupA}/leaderboard", JsonOpts);
        Assert.Contains(initialA!.Items, i => i.DisplayName == "أبو بكر");

        // u1 leaves A.
        var leave = await fx.U1Client.DeleteAsync($"/api/groups/{fx.GroupA}/membership");
        Assert.Equal(HttpStatusCode.NoContent, leave.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fx.U1Client.GetAsync($"/api/groups/{fx.GroupA}/leaderboard")).StatusCode);

        var afterLeave = await fx.U5Client.GetFromJsonAsync<LeaderboardDto>($"/api/groups/{fx.GroupA}/leaderboard", JsonOpts);
        Assert.DoesNotContain(afterLeave!.Items, i => i.DisplayName == "أبو بكر");

        // u1 hides his name via POST /api/sync; u2 immediately sees displayName = null on global board.
        var sync = await fx.U1Client.PostAsJsonAsync("/api/sync", new
        {
            logs = Array.Empty<object>(),
            profile = new
            {
                displayName = "أبو بكر",
                avatarKey = "av1",
                governorate = "cairo",
                enabledHabits = new[] { "fajr" },
                quranGoal = 5,
                showOnLeaderboard = false,
                updatedAt = RankingFixture.DefaultNowUtc.AddMinutes(1),
            },
        });
        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);

        var u2View = await fx.U2Client.GetFromJsonAsync<LeaderboardDto>("/api/leaderboard", JsonOpts);
        Assert.Null(u2View!.Items[1].DisplayName);
        Assert.Null(u2View.Items[1].AvatarKey);
    }

    [Fact]
    public async Task Month_query_validation_and_mine_endpoint_follow_contract()
    {
        using var fx = await RankingFixture.CreateAsync();

        // hy alone -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await fx.U1Client.GetAsync("/api/leaderboard?hy=1448")).StatusCode);
        // hm = 13 -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await fx.U1Client.GetAsync("/api/leaderboard?hy=1448&hm=13")).StatusCode);
        // next month (1448/9 Ramadan) -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await fx.U1Client.GetAsync("/api/leaderboard?hy=1448&hm=9")).StatusCode);
        // two months back (1448/6) -> 404 month_unavailable
        var unavail = await fx.U1Client.GetAsync("/api/leaderboard?hy=1448&hm=6");
        Assert.Equal(HttpStatusCode.NotFound, unavail.StatusCode);
        using (var doc = JsonDocument.Parse(await unavail.Content.ReadAsStringAsync()))
        {
            Assert.Equal("month_unavailable", doc.RootElement.GetProperty("code").GetString());
        }

        // previous month (1448/7 Rajab) -> 200 final (DefaultNowUtc 2027-01-20 is well past FinalizesAt 2027-01-10)
        var prev = await fx.U1Client.GetAsync("/api/leaderboard?hy=1448&hm=7");
        Assert.Equal(HttpStatusCode.OK, prev.StatusCode);
        var prevDto = await prev.Content.ReadFromJsonAsync<LeaderboardDto>(JsonOpts);
        Assert.Equal("final", prevDto!.Month.Status);

        // /me for u3 shows active groups A (1d clipped) and B (4d whole month).
        var mine = await fx.U3Client.GetFromJsonAsync<MyRanksDto>("/api/leaderboard/me", JsonOpts);
        Assert.NotNull(mine);
        Assert.Equal(3, mine.Global!.Rank);
        Assert.Equal(4, mine.Global.FajrMosqueDays);
        Assert.Equal(2, mine.Groups.Count);
        var aRank = mine.Groups.Single(g => g.GroupId == fx.GroupA);
        Assert.Equal(1, aRank.FajrMosqueDays);
        Assert.Equal(4, aRank.MemberCount);
        var bRank = mine.Groups.Single(g => g.GroupId == fx.GroupB);
        Assert.Equal(4, bRank.FajrMosqueDays);
        Assert.Equal(1, bRank.Rank);
        Assert.Null(mine.Honor);
    }

    [Fact]
    public async Task Leaderboard_rate_limiter_returns_429_after_limit()
    {
        var clock = new FakeTimeProvider(RankingFixture.DefaultNowUtc);
        using var fx = await RankingFixture.CreateAsync(
            clock,
            config: new Dictionary<string, string?> { ["Security:RateLimits:leaderboard:PermitLimit"] = "3" });

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await fx.U1Client.GetAsync("/api/leaderboard/me")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, (await fx.U1Client.GetAsync("/api/leaderboard/me")).StatusCode);
    }
}
