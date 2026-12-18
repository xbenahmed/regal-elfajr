using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Rankings;
using static RegalElfajr.Tests.Support.RankingTestHelpers;

namespace RegalElfajr.Tests.Rankings;

public class RankingFinalizerTests
{
    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }

    private sealed class FlakyFinalizer(int failCount) : IRankingFinalizer
    {
        public int Calls { get; private set; }
        public Task<bool> EnsureFinalizedAsync(int hy, int hm, CancellationToken ct = default) => Task.FromResult(false);
        public Task FinalizePreviousIfDueAsync(CancellationToken ct = default)
        {
            Calls++;
            if (Calls <= failCount)
            {
                throw new InvalidOperationException("Simulated finalizer boom");
            }
            return Task.CompletedTask;
        }
    }

    // Rajab 1448 (1448/7): 2026-12-10 .. 2027-01-08. FinalizesAt = 2027-01-10 00:30 Cairo = 2027-01-09 22:30Z.
    private static readonly DateTimeOffset BeforeCutoff = new(2027, 1, 9, 22, 29, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset AtCutoff = new(2027, 1, 9, 22, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Before_FinalizesAt_month_stays_closing_with_no_snapshot_row()
    {
        var clock = new FakeTimeProvider(BeforeCutoff);
        using var fx = await RankingFixture.CreateAsync(clock);

        var finalizer = fx.F.Services.GetRequiredService<IRankingFinalizer>();
        Assert.False(await finalizer.EnsureFinalizedAsync(1448, 7));

        using var scope = fx.F.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<RankingService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var (err, board) = await svc.GlobalAsync(1448, 7, fx.U1);
        Assert.Null(err);
        Assert.Equal("closing", board!.Month.Status);
        Assert.False(await db.RankingMonths.AnyAsync(m => m.HijriYear == 1448 && m.HijriMonth == 7));
    }

    [Fact]
    public async Task After_FinalizesAt_snapshot_writes_header_global_and_active_groups_only()
    {
        var clock = new FakeTimeProvider(AtCutoff);
        using var fx = await RankingFixture.CreateAsync(clock);

        LeaderboardDto liveBefore;
        using (var s1 = fx.F.Services.CreateScope())
        {
            var svc = s1.ServiceProvider.GetRequiredService<RankingService>();
            // Inspect live board before snapshot by reading ledger directly (GlobalAsync auto-finalizes at cutoff).
            var cal = s1.ServiceProvider.GetRequiredService<RankingCalendar>();
            var info = await cal.GetMonthAsync(1448, 7);
            liveBefore = (await svc.GlobalAsync(1448, 7, fx.U1)).Board!;
            Assert.Equal("final", liveBefore.Month.Status);
        }

        using var scope = fx.F.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var header = await db.RankingMonths.AsNoTracking().SingleAsync(m => m.HijriYear == 1448 && m.HijriMonth == 7);
        Assert.Equal(RankingFixture.RajabFrom, header.FromDate);
        Assert.Equal(new DateOnly(2027, 1, 8), header.ToDate);
        Assert.Equal(0, header.HijriOffset);
        Assert.Equal(5, header.RankedUsers); // u5, u1, u3, u2, u4

        var globalRows = await db.MonthlyRankings.AsNoTracking()
            .Where(r => r.HijriYear == 1448 && r.HijriMonth == 7 && r.GroupId == null)
            .OrderBy(r => r.Rank)
            .ThenBy(r => r.UserId)
            .ToListAsync();
        Assert.Equal(5, globalRows.Count);
        Assert.Equal([fx.U5, fx.U1, fx.U3, fx.U2, fx.U4], globalRows.Select(r => r.UserId));

        // Active Group A and Group B have rows; inactive Group C has zero rows.
        var groupARows = await db.MonthlyRankings.AsNoTracking()
            .Where(r => r.HijriYear == 1448 && r.HijriMonth == 7 && r.GroupId == fx.GroupA)
            .ToListAsync();
        Assert.Equal(2, groupARows.Count); // u5, u1 (u3 joined GroupA later on 2027-01-20 -> 0 days in Rajab)

        var groupBRows = await db.MonthlyRankings.AsNoTracking()
            .Where(r => r.HijriYear == 1448 && r.HijriMonth == 7 && r.GroupId == fx.GroupB)
            .ToListAsync();
        Assert.Equal(2, groupBRows.Count); // u3 (3d), u2 (2d)

        Assert.False(await db.MonthlyRankings.AnyAsync(r => r.GroupId == fx.GroupC));
    }

    [Fact]
    public async Task Concurrent_finalizations_create_one_header_and_same_row_count()
    {
        var clock = new FakeTimeProvider(AtCutoff);
        using var fx = await RankingFixture.CreateAsync(clock);
        var finalizer = fx.F.Services.GetRequiredService<IRankingFinalizer>();

        var results = await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => Task.Run(() => finalizer.EnsureFinalizedAsync(1448, 7))));
        Assert.All(results, Assert.True);

        using var scope = fx.F.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.RankingMonths.CountAsync(m => m.HijriYear == 1448 && m.HijriMonth == 7));
        Assert.Equal(9, await db.MonthlyRankings.CountAsync(r => r.HijriYear == 1448 && r.HijriMonth == 7)); // 5 global + 2 A + 2 B
    }

    [Fact]
    public async Task Late_log_and_offset_change_never_alter_snapshot_and_next_month_clamps_to_ToDate_plus_one()
    {
        var clock = new FakeTimeProvider(AtCutoff);
        using var fx = await RankingFixture.CreateAsync(clock);
        var finalizer = fx.F.Services.GetRequiredService<IRankingFinalizer>();
        Assert.True(await finalizer.EnsureFinalizedAsync(1448, 7));

        // Late log on Rajab's last day + Hijri offset changed to +1.
        await SeedMonthAsync(fx.F, fx.U4, RankingFixture.RajabFrom, (30, HabitKeys.Fajr, 2), (30, "dhuhr", 2));
        using (var s1 = fx.F.Services.CreateScope())
        {
            var settings = s1.ServiceProvider.GetRequiredService<AppSettingsService>();
            await settings.SetHijriOffsetAsync(1);
        }

        using var scope = fx.F.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<RankingService>();
        var (err, rajab) = await svc.GlobalAsync(1448, 7, fx.U4);
        Assert.Null(err);
        Assert.Equal("final", rajab!.Month.Status);
        Assert.Equal(1, rajab.Me!.FajrMosqueDays); // unchanged (late log did not change snapshot)
        Assert.Equal(RankingFixture.RajabFrom, rajab.Month.From);

        // Current month Sha'ban (1448/8) normal start at +1 would overlap Rajab; Decision 4 clamps From to 2027-01-09.
        var (err2, shaban) = await svc.GlobalAsync(1448, 8, fx.U1);
        Assert.Null(err2);
        Assert.Equal(new DateOnly(2027, 1, 9), shaban!.Month.From);
    }

    [Fact]
    public async Task Older_unsnapshotted_month_returns_month_unavailable_and_user_deletion_preserves_other_ranks()
    {
        var clock = new FakeTimeProvider(AtCutoff);
        using var fx = await RankingFixture.CreateAsync(clock);

        using (var s1 = fx.F.Services.CreateScope())
        {
            var svc = s1.ServiceProvider.GetRequiredService<RankingService>();
            var (err, _) = await svc.GlobalAsync(1448, 6, fx.U1); // Jumada II: 2 months back before Sha'ban (Wait: AtCutoff is in Sha'ban 1448/8!)
            Assert.Equal("month_unavailable", err);

            // Finalize Rajab (on demand), then delete u1.
            var (_, beforeDel) = await svc.GlobalAsync(1448, 7, fx.U3);
            Assert.Equal(5, beforeDel!.RankedCount);
        }

        using (var s2 = fx.F.Services.CreateScope())
        {
            var db = s2.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Users.Where(u => u.Id == fx.U1).ExecuteDeleteAsync();
        }

        using (var s3 = fx.F.Services.CreateScope())
        {
            var svc = s3.ServiceProvider.GetRequiredService<RankingService>();
            var (_, afterDel) = await svc.GlobalAsync(1448, 7, fx.U3);
            Assert.Equal(4, afterDel!.RankedCount);
            Assert.Equal(3, afterDel.Me!.Rank); // u3 kept stored rank 3 (u5 = 1, u1 deleted, u3 = 3)
        }
    }

    [Fact]
    public async Task Finalizer_service_catches_errors_logs_and_keeps_running_on_next_tick()
    {
        var clock = new FakeTimeProvider(AtCutoff);
        var flaky = new FlakyFinalizer(failCount: 1);
        var logger = new ListLogger<RankingFinalizerService>();
        var service = new RankingFinalizerService(flaky, clock, logger);

        using var cts = new CancellationTokenSource();
        var runTask = service.StartAsync(cts.Token);

        // Give the initial tick a moment to execute and catch the exception cleanly.
        for (var i = 0; i < 20 && flaky.Calls < 1; i++)
        {
            await Task.Delay(15);
        }
        Assert.Equal(1, flaky.Calls);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error);

        // Advance timer by 10 minutes -> second tick runs without throwing.
        clock.Advance(RankingFinalizerService.TickInterval);
        for (var i = 0; i < 20 && flaky.Calls < 2; i++)
        {
            await Task.Delay(15);
        }
        Assert.Equal(2, flaky.Calls);

        await cts.CancelAsync();
        await service.StopAsync(CancellationToken.None);
        await runTask;
    }
}
