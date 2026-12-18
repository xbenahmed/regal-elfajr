using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Rankings;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.AccountTestHelpers;

namespace RegalElfajr.Tests.Rankings;

public sealed class MonthlyUserStatParityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task MonthlyUserStat_matches_full_MonthLedger_recompute_across_edits_white_days_and_streaks()
    {
        using var f = new ApiFactory(time: new FixedClock(Now));
        f.EnsureDatabase();

        var client = f.CreateApiClient();
        await client.RegisterAsync("parity@ex.com", "pass-123456");

        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Email == "parity@ex.com");
        var cal = scope.ServiceProvider.GetRequiredService<RankingCalendar>();
        var cur = await cal.CurrentAsync();
        var info = await cal.GetMonthAsync(cur.Year, cur.Month);

        var today = DateOnly.FromDateTime(Now.UtcDateTime);
        var yesterday = today.AddDays(-1);
        var dayBefore = info.From.AddDays(-1);
        var white13 = info.From.AddDays(12);
        var nonWhite12 = info.From.AddDays(11);

        // Seed older historical rows directly (cross-month streak + month day 1), then push recent logs + LWW edit through /api/sync
        db.DailyLogs.AddRange(
            new DailyLog { UserId = user.Id, Date = dayBefore, HabitKey = HabitKeys.Fajr, Value = 2, UpdatedAt = Now.AddDays(-10), Version = 1 },
            new DailyLog { UserId = user.Id, Date = info.From, HabitKey = HabitKeys.Fajr, Value = 2, UpdatedAt = Now.AddDays(-9), Version = 2 });
        if (white13 <= today)
            db.DailyLogs.Add(new DailyLog { UserId = user.Id, Date = white13, HabitKey = "fast_white", Value = 1, UpdatedAt = Now.AddHours(-3), Version = 3 });
        if (nonWhite12 <= today)
            db.DailyLogs.Add(new DailyLog { UserId = user.Id, Date = nonWhite12, HabitKey = "fast_white", Value = 1, UpdatedAt = Now.AddHours(-3), Version = 4 });
        await db.SaveChangesAsync();

        var sync1 = await client.PostAsJsonAsync("/api/sync", new
        {
            cursor = (string?)null,
            timeZone = "Africa/Cairo",
            profile = (object?)null,
            logs = new[]
            {
                new { date = yesterday.ToString("yyyy-MM-dd"), habitKey = "fajr", value = 1, updatedAt = Now.AddHours(-2) },
                new { date = today.ToString("yyyy-MM-dd"), habitKey = "fajr", value = 2, updatedAt = Now.AddHours(-2) },
            },
        });
        Assert.Equal(HttpStatusCode.OK, sync1.StatusCode);

        // Edit via later LWW sync: upgrade yesterday from home (1) to mosque (2)
        var sync2 = await client.PostAsJsonAsync("/api/sync", new
        {
            cursor = (string?)null,
            timeZone = "Africa/Cairo",
            profile = (object?)null,
            logs = new[]
            {
                new { date = yesterday.ToString("yyyy-MM-dd"), habitKey = "fajr", value = 2, updatedAt = Now },
            },
        });
        Assert.Equal(HttpStatusCode.OK, sync2.StatusCode);

        // Compare incremental MonthlyUserStat against full MonthLedger recompute
        var stat = await db.MonthlyUserStats.AsNoTracking()
            .SingleAsync(s => s.HijriYear == cur.Year && s.HijriMonth == cur.Month && s.UserId == user.Id);
        var full = await MonthLedger.BuildAsync(db, info.From, info.To, info.Offset, today);
        var expected = full.StatsFor(user.Id);

        Assert.Equal(expected.FajrMosqueDays, stat.FajrMosqueDays);
        Assert.Equal(expected.Points, stat.Points);
        Assert.Equal(expected.LongestStreak, stat.LongestStreak);

        // Tamper with aggregate row, run full rebuild, confirm exact parity restored
        await db.MonthlyUserStats
            .Where(s => s.HijriYear == cur.Year && s.HijriMonth == cur.Month && s.UserId == user.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Points, 999999).SetProperty(s => s.FajrMosqueDays, 0));

        var statSvc = scope.ServiceProvider.GetRequiredService<MonthlyUserStatService>();
        var rebuilt = await statSvc.RebuildMonthAsync(cur.Year, cur.Month);
        Assert.Equal(1, rebuilt);

        var restored = await db.MonthlyUserStats.AsNoTracking()
            .SingleAsync(s => s.HijriYear == cur.Year && s.HijriMonth == cur.Month && s.UserId == user.Id);
        Assert.Equal(expected.FajrMosqueDays, restored.FajrMosqueDays);
        Assert.Equal(expected.Points, restored.Points);
        Assert.Equal(expected.LongestStreak, restored.LongestStreak);
    }
}
