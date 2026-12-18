using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Rankings;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.GroupTestHelpers;
using static RegalElfajr.Tests.Support.RankingTestHelpers;

namespace RegalElfajr.Tests.Rankings;

public class RankingServiceTests
{
    [Fact]
    public async Task Global_board_matches_hand_count_cross_month_bonus_and_visibility()
    {
        using var fx = await RankingFixture.CreateAsync();
        using var scope = fx.F.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<RankingService>();

        var (err, board) = await svc.GlobalAsync(1448, 8, fx.U1);
        Assert.Null(err);
        Assert.NotNull(board);
        Assert.Equal("global", board.Scope);
        Assert.Equal(5, board.RankedCount); // u5, u1, u3, u2, u4 (u6 excluded: 0 mosque days)

        // Rank order: u5 (5d, 63pts) -> u1 (5d, 60pts) -> u3 (4d) -> u2 (3d) -> u4 (2d)
        Assert.Equal(5, board.Items.Count);
        Assert.Null(board.Items[0].DisplayName); // u5 hidden, viewed by u1
        Assert.Null(board.Items[0].AvatarKey);
        Assert.Equal(5, board.Items[0].FajrMosqueDays);
        Assert.False(board.Items[0].IsMe);

        Assert.Equal("أبو بكر", board.Items[1].DisplayName);
        Assert.True(board.Items[1].IsMe);
        Assert.Equal(2, board.Me!.Rank);
        Assert.Equal(60, board.Me.Points); // 5*10 + 10 cross-month bonus on Sha'ban day 2
        Assert.Equal(5, board.Me.LongestStreak);
        Assert.False(board.Me.Hidden);

        // u5's own view sees himself with real name and Hidden = true; u6 gets Me = null.
        var (_, selfBoard) = await svc.GlobalAsync(1448, 8, fx.U5);
        Assert.Equal("حمزة", selfBoard!.Items[0].DisplayName);
        Assert.True(selfBoard.Items[0].IsMe);
        Assert.True(selfBoard.Me!.Hidden);
        Assert.Equal(63, selfBoard.Me.Points);

        var (_, u6Board) = await svc.GlobalAsync(1448, 8, fx.U6);
        Assert.Null(u6Board!.Me);
    }

    [Fact]
    public async Task Group_boards_clip_to_joinedOn_and_hide_non_members()
    {
        using var fx = await RankingFixture.CreateAsync();
        using var scope = fx.F.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<RankingService>();

        // Group A: u5 (5d), u1 (5d), u3 (joined today -> 1d), u6 excluded, u2 not in A.
        var (errA, boardA) = await svc.GroupAsync(fx.GroupA, 1448, 8, fx.U1);
        Assert.Null(errA);
        Assert.Equal(4, boardA!.MemberCount); // u1, u3, u5, u6
        Assert.Equal(3, boardA.RankedCount); // u5, u1, u3
        Assert.Equal([5, 5, 1], boardA.Items.Select(i => i.FajrMosqueDays));

        // Group B: u3 joined before month -> full 4d ahead of u2 (3d).
        var (errB, boardB) = await svc.GroupAsync(fx.GroupB, 1448, 8, fx.U3);
        Assert.Null(errB);
        Assert.Equal(2, boardB!.MemberCount);
        Assert.Equal([4, 3], boardB.Items.Select(i => i.FajrMosqueDays));
        Assert.True(boardB.Items[0].IsMe);

        // u1 cannot read B or inactive C.
        var (errForbidden, _) = await svc.GroupAsync(fx.GroupB, 1448, 8, fx.U1);
        Assert.Equal("group_not_found", errForbidden);
        var (errInactive, _) = await svc.GroupAsync(fx.GroupC, 1448, 8, fx.AId);
        Assert.Equal("group_not_found", errInactive);
    }

    [Fact]
    public async Task Member_joining_mid_run_lacks_7_day_bonus_in_group_points()
    {
        using var fx = await RankingFixture.CreateAsync();
        var (_, lateId) = await fx.F.SignedInAsync("midrun@x.com");
        var groupId = (await CreateGroupAsync(fx.F, "مجموعة", "RNK-MIDRN")).Id;
        // Joined on Sha'ban day 4 (2027-01-12): prayed days 1..7 -> global gets 70+10 = 80, group gets days 4..7 = 40.
        await AddMemberAsync(fx.F, groupId, lateId, RankingFixture.ShabanFrom.AddDays(3));
        await SeedMonthAsync(fx.F, lateId, RankingFixture.ShabanFrom,
            Enumerable.Range(1, 7).Select(d => (d, HabitKeys.Fajr, 2)).ToArray());

        using var scope = fx.F.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<RankingService>();

        var (_, globalBoard) = await svc.GlobalAsync(1448, 8, lateId);
        Assert.Equal(7, globalBoard!.Me!.FajrMosqueDays);
        Assert.Equal(80, globalBoard.Me.Points);

        var (_, groupBoard) = await svc.GroupAsync(groupId, 1448, 8, lateId);
        Assert.Equal(4, groupBoard!.Me!.FajrMosqueDays);
        Assert.Equal(40, groupBoard.Me.Points);
    }

    [Fact]
    public async Task Leaving_group_drops_member_immediately_while_ledger_is_cached_and_ttl_offset_rebuild()
    {
        using var fx = await RankingFixture.CreateAsync();
        var counter = fx.F.Services.GetRequiredService<RankingLedgerCounter>();

        using (var s1 = fx.F.Services.CreateScope())
        {
            var svc = s1.ServiceProvider.GetRequiredService<RankingService>();
            await svc.GroupAsync(fx.GroupA, 1448, 8, fx.U5);
            Assert.Equal(1, counter.Builds);

            // Second read within 5 min reuses cached ledger.
            await svc.GlobalAsync(1448, 8, fx.U1);
            Assert.Equal(1, counter.Builds);
        }

        // u1 leaves A: next Group A read drops u1 at once without building a new ledger!
        await RemoveMemberAsync(fx.F, fx.GroupA, fx.U1);
        using (var s2 = fx.F.Services.CreateScope())
        {
            var svc = s2.ServiceProvider.GetRequiredService<RankingService>();
            var (_, boardAfterLeave) = await svc.GroupAsync(fx.GroupA, 1448, 8, fx.U5);
            Assert.Equal(1, counter.Builds);
            Assert.Equal(3, boardAfterLeave!.MemberCount);
            Assert.Equal(2, boardAfterLeave.RankedCount); // u5 and u3 only
            Assert.DoesNotContain(boardAfterLeave.Items, i => i.DisplayName == "أبو بكر");

            // Advance past Ttl -> rebuilds.
            fx.Clock.Advance(LeaderboardCache.Ttl);
            await svc.GlobalAsync(1448, 8, fx.U5);
            Assert.Equal(2, counter.Builds);

            // Offset change changes cache key -> rebuilds immediately.
            var settings = s2.ServiceProvider.GetRequiredService<AppSettingsService>();
            await settings.SetHijriOffsetAsync(1);
            await svc.GlobalAsync(1448, 8, fx.U5);
            Assert.Equal(3, counter.Builds);
        }
    }

    [Fact]
    public async Task Randomized_30_users_and_70_day_run_match_PointsEngine()
    {
        var clock = new FakeTimeProvider(RankingFixture.DefaultNowUtc);
        using var f = new ApiFactory(
            time: clock,
            config: new Dictionary<string, string?> { ["Security:RateLimits:register:PermitLimit"] = "100" });
        f.EnsureDatabase();

        var rng = new Random(42);
        var from = RankingFixture.ShabanFrom;
        var today = RankingFixture.DefaultToday;
        var expected = new Dictionary<Guid, MonthStats>();
        var goals = new Dictionary<Guid, int>();

        // User 0 has a 70-day run ending on day 5 of Sha'ban (spans two 63-day lookback chunks!).
        var (_, streakUser) = await f.SignedInAsync("rand-streak@x.com");
        var streakStart = from.AddDays(-65); // 65 pre-range + 5 in-range = 70 days
        var streakLogs = Enumerable.Range(0, 70)
            .Select(i => (streakStart.AddDays(i), HabitKeys.Fajr, 2))
            .ToArray();
        await SeedLogsAsync(f, streakUser, streakLogs);
        var streakMap = streakLogs.ToDictionary(
            x => x.Item1,
            x => (IReadOnlyDictionary<string, int>)new Dictionary<string, int> { [x.Item2] = x.Item3 });
        var preMosque = streakLogs.Where(x => x.Item1 < from).Select(x => x.Item1).ToHashSet();
        expected[streakUser] = PointsEngine.Compute(streakMap, from, today, 5, PointsEngine.RunEndingAt(preMosque, from.AddDays(-1)));

        string[] extraHabits = ["dhuhr", "asr", "quran", "azkar_am", "fast_mon_thu", "fast_white"];
        for (var u = 1; u <= 29; u++)
        {
            var (_, uid) = await f.SignedInAsync($"rand-{u}@x.com");
            var goal = rng.Next(1, 10);
            goals[uid] = goal;
            await SetQuranGoalAsync(f, uid, goal);

            var userLogs = new List<(DateOnly Date, string Habit, int Value)>();
            var userDays = new Dictionary<DateOnly, Dictionary<string, int>>();
            var userPreMosque = new HashSet<DateOnly>();

            for (var d = -20; d <= 11; d++)
            {
                var date = from.AddDays(d);
                if (date > today) continue;
                if (rng.NextDouble() < 0.75)
                {
                    var val = rng.Next(0, 3);
                    userLogs.Add((date, HabitKeys.Fajr, val));
                    userDays[date] = new Dictionary<string, int> { [HabitKeys.Fajr] = val };
                    if (date < from && val == 2) userPreMosque.Add(date);
                }
                foreach (var h in extraHabits)
                {
                    if (rng.NextDouble() < 0.4)
                    {
                        var v = h == "quran" ? rng.Next(1, 12) : h is "dhuhr" or "asr" ? rng.Next(1, 3) : 1;
                        userLogs.Add((date, h, v));
                        if (!userDays.TryGetValue(date, out var dm)) userDays[date] = dm = new();
                        dm[h] = v;
                    }
                }
            }

            if (userLogs.Count > 0)
            {
                await SeedLogsAsync(f, uid, [.. userLogs]);
            }
            var ro = userDays.ToDictionary(kv => kv.Key, kv => (IReadOnlyDictionary<string, int>)kv.Value);
            expected[uid] = PointsEngine.Compute(ro, from, today, goal, PointsEngine.RunEndingAt(userPreMosque, from.AddDays(-1)));
        }

        using var scope = f.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<RankingService>();

        // Check every expected user against global board / Me view.
        foreach (var (uid, exp) in expected)
        {
            var (err, board) = await svc.GlobalAsync(1448, 8, uid);
            Assert.Null(err);
            if (exp.FajrMosqueDays == 0)
            {
                Assert.Null(board!.Me);
            }
            else
            {
                Assert.NotNull(board!.Me);
                Assert.Equal(exp.FajrMosqueDays, board.Me!.FajrMosqueDays);
                Assert.Equal(exp.Points, board.Me.Points);
                Assert.Equal(exp.LongestStreak, board.Me.LongestStreak);
            }
        }
    }
}
