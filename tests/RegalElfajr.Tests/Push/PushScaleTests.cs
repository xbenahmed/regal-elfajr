using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Domain.Prayer;
using RegalElfajr.Api.Features.Push;
using PrayerEnum = RegalElfajr.Api.Domain.Prayer.Prayer;

namespace RegalElfajr.Tests.Push;

public sealed class PushScaleTests
{
    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
    private static readonly DateTimeOffset FajrAt = new(2026, 12, 18, 3, 15, 0, TimeSpan.Zero); // 05:15 Cairo
    private static PrayerDay TimesFor(string gov, DateOnly date)
    {
        var fajr = new DateTimeOffset(date.ToDateTime(new TimeOnly(3, 15)), TimeSpan.Zero);
        return new(date, fajr, fajr.AddHours(1.5), fajr.AddHours(7), fajr.AddHours(10), fajr.AddHours(12), fajr.AddHours(14));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Spread_window_ends_at_scheduled_time_for_before_prayer_and_spreads_after_for_fajr_log()
    {
        var spread = TimeSpan.FromMinutes(3);
        var grace = TimeSpan.FromMinutes(10);
        var prefs = new ReminderPrefs(
            new Dictionary<PrayerEnum, int> { [PrayerEnum.Fajr] = 15 },
            "cairo",
            Cairo,
            FajrLogReminder: true);

        var scheduledBefore = FajrAt.AddMinutes(-15);
        var scheduledFajrLog = FajrAt.AddMinutes(PushReminderData.FajrLogAfterMinutes);

        // Across 100 distinct subscriptions, pre-prayer reminders are always due in [scheduled - 3m, scheduled] (never late),
        // and FajrLog reminders are always due in [scheduled, scheduled + 3m].
        for (var i = 0; i < 100; i++)
        {
            var id = Guid.NewGuid();
            var offset = ReminderScheduler.SpreadOffset(id, spread);
            Assert.InRange(offset, TimeSpan.Zero, spread);

            var beforeRes = ReminderScheduler.Due(prefs, scheduledBefore.AddMinutes(-10), scheduledBefore, TimesFor, grace, spread, id);
            var fajrDue = Assert.Single(beforeRes.Send, r => r.Kind == ReminderKind.BeforePrayer);
            Assert.InRange(fajrDue.DueAt, scheduledBefore - spread, scheduledBefore);

            var afterRes = ReminderScheduler.Due(prefs, scheduledFajrLog.AddMinutes(-10), scheduledFajrLog + spread, TimesFor, grace, spread, id);
            var logDue = Assert.Single(afterRes.Send, r => r.Kind == ReminderKind.FajrLog);
            Assert.InRange(logDue.DueAt, scheduledFajrLog, scheduledFajrLog + spread);
        }
    }

    private sealed class InMemoryPushStore(IReadOnlyList<ActiveSubscription> rows) : IPushSubscriptionStore
    {
        private readonly ConcurrentDictionary<(Guid, string, DateOnly), byte> _claims = new();
        public readonly ConcurrentBag<Guid> Deleted = new();
        public int BatchCalls;

        public Task<IReadOnlyList<ActiveSubscription>> LoadActiveAsync(CancellationToken ct) =>
            Task.FromResult(rows);

        public Task<IReadOnlyList<ActiveSubscription>> LoadBatchAsync(Guid? afterId, int take, CancellationToken ct)
        {
            Interlocked.Increment(ref BatchCalls);
            var batch = rows
                .Where(s => afterId is null || s.Id.CompareTo(afterId.Value) > 0)
                .OrderBy(s => s.Id)
                .Take(take)
                .ToList();
            return Task.FromResult<IReadOnlyList<ActiveSubscription>>(batch);
        }

        public Task<bool> TryClaimSendAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, DateTimeOffset now, CancellationToken ct) =>
            Task.FromResult(_claims.TryAdd((subscriptionId, prayerKey, cairoDate), 1));

        public Task ReleaseClaimAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, CancellationToken ct)
        {
            _claims.TryRemove((subscriptionId, prayerKey, cairoDate), out _);
            return Task.CompletedTask;
        }

        public Task ApplyAsync(IReadOnlyList<SubscriptionOutcome> outcomes, CancellationToken ct)
        {
            foreach (var o in outcomes.Where(x => x.Delete)) Deleted.Add(o.Id);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSender(Func<PushTarget, PushSendStatus> handler) : IPushSender
    {
        public int Calls;
        public Task<PushSendResult> SendAsync(PushTarget target, PushMessage message, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(new PushSendResult(handler(target)));
        }
    }

    [Fact]
    public async Task Dispatcher_is_idempotent_across_retries_and_overlapping_ticks()
    {
        var id = Guid.NewGuid();
        var sub = new ActiveSubscription(
            id, new PushTarget("https://fcm.googleapis.com/1", "k", "a"),
            "cairo", "Africa/Cairo", "ar",
            new Dictionary<PrayerEnum, int> { [PrayerEnum.Fajr] = 15 },
            FajrLogReminder: false, FajrLoggedOn: null,
            LastReminderAt: FajrAt.AddMinutes(-30), FailureCount: 0);

        var store = new InMemoryPushStore([sub]);
        var sender = new FakeSender(_ => PushSendStatus.Sent);
        var opts = Options.Create(new PushOptions
        {
            PublicKey = "pub", PrivateKey = "priv", Subject = "mailto:t@ex.com",
            BatchSize = 10, MaxConcurrency = 4, SpreadMinutes = 0, MaxRetries = 1, RetryBaseDelayMs = 0,
        });
        var dispatcher = new PushDispatcher(store, sender, new PrayerDayCache(TimesFor), new FixedTime(FajrAt.AddMinutes(-14)), opts, NullLogger<PushDispatcher>.Instance);

        var first = await dispatcher.TickAsync(default);
        // Simulate overlapping tick / restart with stale watermark
        var second = await dispatcher.TickAsync(default);

        Assert.Equal(1, first);
        Assert.Equal(0, second);
        Assert.Equal(1, sender.Calls);
    }

    [Fact]
    public async Task Dispatcher_retries_transient_failures_and_never_retries_gone()
    {
        var okAfterRetryId = Guid.NewGuid();
        var goneId = Guid.NewGuid();
        var rows = new[]
        {
            new ActiveSubscription(okAfterRetryId, new PushTarget("https://fcm.googleapis.com/retry", "k", "a"),
                "cairo", "Africa/Cairo", "ar", new Dictionary<PrayerEnum, int> { [PrayerEnum.Fajr] = 15 },
                false, null, FajrAt.AddMinutes(-30), 0),
            new ActiveSubscription(goneId, new PushTarget("https://fcm.googleapis.com/gone", "k", "a"),
                "cairo", "Africa/Cairo", "ar", new Dictionary<PrayerEnum, int> { [PrayerEnum.Fajr] = 15 },
                false, null, FajrAt.AddMinutes(-30), 0),
        };

        var retryAttempts = 0;
        var goneAttempts = 0;
        var store = new InMemoryPushStore(rows);
        var sender = new FakeSender(t =>
        {
            if (t.Endpoint.EndsWith("/gone"))
            {
                Interlocked.Increment(ref goneAttempts);
                return PushSendStatus.Gone;
            }
            return Interlocked.Increment(ref retryAttempts) == 1 ? PushSendStatus.Failed : PushSendStatus.Sent;
        });

        var opts = Options.Create(new PushOptions
        {
            PublicKey = "pub", PrivateKey = "priv", Subject = "mailto:t@ex.com",
            BatchSize = 10, MaxConcurrency = 2, SpreadMinutes = 0, MaxRetries = 2, RetryBaseDelayMs = 1,
        });
        var dispatcher = new PushDispatcher(store, sender, new PrayerDayCache(TimesFor), new FixedTime(FajrAt.AddMinutes(-14)), opts, NullLogger<PushDispatcher>.Instance);

        var sent = await dispatcher.TickAsync(default);
        Assert.Equal(1, sent);
        Assert.Equal(2, retryAttempts);
        Assert.Equal(1, goneAttempts);
        Assert.Equal([goneId], store.Deleted.ToArray());
    }

    [Fact]
    public async Task Dispatcher_sends_20k_notifications_in_batches_under_256mb()
    {
        const int total = 20_000;
        var rows = new List<ActiveSubscription>(total);
        for (var i = 0; i < total; i++)
        {
            var isGone = i % 20 == 0; // 1,000 expired (404/410)
            rows.Add(new ActiveSubscription(
                Guid.NewGuid(),
                new PushTarget(isGone ? $"https://fcm.googleapis.com/gone/{i}" : $"https://fcm.googleapis.com/ok/{i}", "p256dh", "auth"),
                "cairo", "Africa/Cairo", "ar",
                new Dictionary<PrayerEnum, int> { [PrayerEnum.Fajr] = 15 },
                false, null, FajrAt.AddMinutes(-30), 0));
        }
        rows.Sort((a, b) => a.Id.CompareTo(b.Id));

        var store = new InMemoryPushStore(rows);
        var sender = new FakeSender(t => t.Endpoint.Contains("/gone/") ? PushSendStatus.Gone : PushSendStatus.Sent);
        var opts = Options.Create(new PushOptions
        {
            PublicKey = "pub", PrivateKey = "priv", Subject = "mailto:t@ex.com",
            BatchSize = 500, MaxConcurrency = 32, SpreadMinutes = 3, MaxRetries = 1, RetryBaseDelayMs = 0,
        });

        var dispatcher = new PushDispatcher(store, sender, new PrayerDayCache(TimesFor), new FixedTime(FajrAt.AddMinutes(-14)), opts, NullLogger<PushDispatcher>.Instance);
        var sw = Stopwatch.StartNew();
        var sent = await dispatcher.TickAsync(default);
        sw.Stop();

        var managedMb = GC.GetTotalMemory(forceFullCollection: true) / (1024.0 * 1024.0);
        Assert.Equal(19_000, sent);
        Assert.Equal(1_000, store.Deleted.Count);
        Assert.True(store.BatchCalls >= 40, $"Expected >= 40 batches of 500, got {store.BatchCalls}");
        Assert.True(managedMb < 256.0, $"Expected managed memory < 256 MB, got {managedMb:F1} MB");
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(30), $"20k dispatch took too long: {sw.Elapsed}");
    }

    [Fact]
    public async Task PrunePushSendLogs_keeps_last_two_days_and_deletes_older_rows_in_batches()
    {
        using var f = new RegalElfajr.Tests.Support.ApiFactory();
        f.EnsureDatabase();
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RegalElfajr.Api.Data.AppDbContext>();

        var sub = new RegalElfajr.Api.Domain.PushSubscription
        {
            Id = Guid.NewGuid(),
            Endpoint = "https://fcm.googleapis.com/prune",
            EndpointHash = new byte[32],
            P256dh = "p",
            Auth = "a",
            Governorate = "cairo",
            TimeZone = "Africa/Cairo",
            Digits = "ar",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            LastReminderAt = DateTimeOffset.UtcNow,
        };
        db.PushSubscriptions.Add(sub);

        var today = new DateOnly(2026, 12, 19);
        db.PushSendLogs.AddRange(
            new RegalElfajr.Api.Domain.PushSendLog { SubscriptionId = sub.Id, PrayerKey = "fajr", CairoDate = today.AddDays(-5), SentAt = DateTimeOffset.UtcNow },
            new RegalElfajr.Api.Domain.PushSendLog { SubscriptionId = sub.Id, PrayerKey = "dhuhr", CairoDate = today.AddDays(-4), SentAt = DateTimeOffset.UtcNow },
            new RegalElfajr.Api.Domain.PushSendLog { SubscriptionId = sub.Id, PrayerKey = "asr", CairoDate = today.AddDays(-3), SentAt = DateTimeOffset.UtcNow },
            new RegalElfajr.Api.Domain.PushSendLog { SubscriptionId = sub.Id, PrayerKey = "fajr", CairoDate = today.AddDays(-2), SentAt = DateTimeOffset.UtcNow },
            new RegalElfajr.Api.Domain.PushSendLog { SubscriptionId = sub.Id, PrayerKey = "fajr", CairoDate = today.AddDays(-1), SentAt = DateTimeOffset.UtcNow },
            new RegalElfajr.Api.Domain.PushSendLog { SubscriptionId = sub.Id, PrayerKey = "fajr", CairoDate = today, SentAt = DateTimeOffset.UtcNow }
        );
        await db.SaveChangesAsync();

        var deleted = await RegalElfajr.Api.Features.Rankings.MonthlyUserStatRebuildService.PrunePushSendLogsAsync(
            db, today, retentionDays: 2, batchSize: 2);

        Assert.Equal(3, deleted);
        var remaining = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
            db.PushSendLogs.OrderBy(l => l.CairoDate));
        Assert.Equal(3, remaining.Count);
        Assert.Equal(today.AddDays(-2), remaining[0].CairoDate);
        Assert.Equal(today, remaining[^1].CairoDate);
    }

    private sealed class ConcurrentTrackingStore(
        IReadOnlyList<ActiveSubscription> rows,
        ConcurrentDictionary<(Guid, string, DateOnly), byte> claims) : IPushSubscriptionStore
    {
        private int _inFlight;
        public Task<IReadOnlyList<ActiveSubscription>> LoadActiveAsync(CancellationToken ct) => Task.FromResult(rows);
        public Task<IReadOnlyList<ActiveSubscription>> LoadBatchAsync(Guid? afterId, int take, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ActiveSubscription>>(
                rows.Where(s => afterId is null || s.Id.CompareTo(afterId.Value) > 0).OrderBy(s => s.Id).Take(take).ToList());

        public async Task<bool> TryClaimSendAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, DateTimeOffset now, CancellationToken ct)
        {
            // Mirrors EF Core DbContext: fails loudly if two workers ever share the same scoped store instance.
            if (Interlocked.Increment(ref _inFlight) > 1)
            {
                Interlocked.Decrement(ref _inFlight);
                throw new InvalidOperationException("A second operation was started on this context instance before a previous operation completed.");
            }
            try
            {
                await Task.Delay(15, ct);
                return claims.TryAdd((subscriptionId, prayerKey, cairoDate), 1);
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        }

        public async Task ReleaseClaimAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, CancellationToken ct)
        {
            await Task.Delay(5, ct);
            claims.TryRemove((subscriptionId, prayerKey, cairoDate), out _);
        }

        public Task ApplyAsync(IReadOnlyList<SubscriptionOutcome> outcomes, CancellationToken ct) => Task.CompletedTask;
    }

    [Fact]
    public async Task Dispatcher_isolates_store_scope_per_worker_when_twelve_subs_are_due_together()
    {
        const int count = 12;
        var fajr = PrayerCalculator.Compute(new DateOnly(2026, 12, 19), 30.0444, 31.2357).Fajr;
        var due = fajr.AddMinutes(-30);
        var subs = Enumerable.Range(0, count).Select(i => new ActiveSubscription(
            Guid.NewGuid(),
            new PushTarget($"https://fcm.googleapis.com/concurrent/{i}", "p256dh", "auth"),
            "cairo", "Africa/Cairo", "ar",
            new Dictionary<PrayerEnum, int> { [PrayerEnum.Fajr] = 30 },
            FajrLogReminder: false, FajrLoggedOn: null,
            LastReminderAt: due.AddHours(-1), FailureCount: 0)).ToList();

        var claims = new ConcurrentDictionary<(Guid, string, DateOnly), byte>();
        var services = new ServiceCollection();
        services.AddScoped<IPushSubscriptionStore>(_ => new ConcurrentTrackingStore(subs, claims));
        services.AddSingleton<IPushSender>(new FakeSender(_ => PushSendStatus.Sent));
        services.AddSingleton<PrayerDayCache>();
        services.AddSingleton<TimeProvider>(new FixedTime(due));
        services.AddSingleton(Options.Create(new PushOptions
        {
            PublicKey = "pub", PrivateKey = "priv", Subject = "mailto:t@ex.com",
            BatchSize = 50, MaxConcurrency = 6, SpreadMinutes = 0, MaxRetries = 0, RetryBaseDelayMs = 0,
        }));
        services.AddLogging();
        services.AddScoped<PushDispatcher>();

        using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<PushDispatcher>();

        var firstSent = await dispatcher.TickAsync(default);
        var secondSent = await dispatcher.TickAsync(default);

        Assert.Equal(count, firstSent);
        Assert.Equal(count, claims.Count);
        Assert.Equal(0, secondSent);
    }

    [Fact]
    public async Task Dispatcher_handles_twelve_concurrent_due_subs_with_real_ef_dbcontexts()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"rf-push-conc-{Guid.NewGuid():N}.db");
        try
        {
            var connStr = $"Data Source={dbPath};Cache=Shared;Default Timeout=30";
            var fajr = PrayerCalculator.Compute(new DateOnly(2026, 12, 19), 30.0444, 31.2357).Fajr;
            var due = fajr.AddMinutes(-30);

            var services = new ServiceCollection();
            services.AddDbContext<RegalElfajr.Api.Data.AppDbContext>(o => o.UseSqlite(connStr));
            services.AddScoped<IPushSubscriptionStore, EfPushSubscriptionStore>();
            services.AddSingleton<IPushSender>(new FakeSender(_ => PushSendStatus.Sent));
            services.AddSingleton<PrayerDayCache>();
            services.AddSingleton<TimeProvider>(new FixedTime(due));
            services.AddSingleton(Options.Create(new PushOptions
            {
                PublicKey = "pub", PrivateKey = "priv", Subject = "mailto:t@ex.com",
                BatchSize = 50, MaxConcurrency = 6, SpreadMinutes = 0, MaxRetries = 0, RetryBaseDelayMs = 0,
            }));
            services.AddLogging();
            services.AddScoped<PushDispatcher>();

            using var provider = services.BuildServiceProvider();
            using (var setup = provider.CreateScope())
            {
                var db = setup.ServiceProvider.GetRequiredService<RegalElfajr.Api.Data.AppDbContext>();
                await db.Database.EnsureCreatedAsync();
                await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
                for (var i = 0; i < 12; i++)
                {
                    var ep = $"https://fcm.googleapis.com/ef-conc/{i}";
                    db.PushSubscriptions.Add(new RegalElfajr.Api.Domain.PushSubscription
                    {
                        Id = Guid.NewGuid(),
                        Endpoint = ep,
                        EndpointHash = PushSubscriptionService.HashEndpoint(ep),
                        P256dh = "p",
                        Auth = "a",
                        Governorate = "cairo",
                        TimeZone = "Africa/Cairo",
                        Digits = "ar",
                        FajrMinutes = 30,
                        CreatedAt = due.AddHours(-1),
                        UpdatedAt = due.AddHours(-1),
                        LastReminderAt = due.AddHours(-1),
                    });
                }
                await db.SaveChangesAsync();
            }

            await using var scope = provider.CreateAsyncScope();
            var dispatcher = scope.ServiceProvider.GetRequiredService<PushDispatcher>();
            var sent = await dispatcher.TickAsync(default);
            Assert.Equal(12, sent);

            using var verify = provider.CreateScope();
            var verifyDb = verify.ServiceProvider.GetRequiredService<RegalElfajr.Api.Data.AppDbContext>();
            var rows = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(verifyDb.PushSubscriptions);
            Assert.All(rows, r => Assert.Equal(0, r.FailureCount));
            Assert.Equal(12, await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(verifyDb.PushSendLogs));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var f in new[] { dbPath, dbPath + "-wal", dbPath + "-shm" })
                if (File.Exists(f)) File.Delete(f);
        }
    }
}
