using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Logs;
using RegalElfajr.Api.Features.Rankings;

namespace RegalElfajr.Tests.Logs;

public sealed class LogSyncServiceTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero));
    private readonly Guid _alice = Guid.NewGuid();
    private readonly Guid _bob = Guid.NewGuid();
    private readonly DbContextOptions<AppDbContext> _options;

    public LogSyncServiceTests()
    {
        _conn.Open();
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options;
        using var db = new AppDbContext(_options);
        db.Database.EnsureCreated();
        foreach (var (id, name) in new[] { (_alice, "alice"), (_bob, "bob") })
            db.Users.Add(new AppUser
            {
                Id = id, UserName = name, NormalizedUserName = name.ToUpperInvariant(), Email = name + "@x.com",
                NormalizedEmail = (name + "@X.COM").ToUpperInvariant(), DisplayName = name, AvatarKey = "av1",
                SettingsUpdatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            });
        db.SaveChanges();
    }

    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    public void Dispose() { _cache.Dispose(); _conn.Dispose(); }

    private LogSyncService Service(int pageSize = 1000)
    {
        var db = new AppDbContext(_options);
        var settings = new AppSettingsService(db, _cache, _time, NullLogger<AppSettingsService>.Instance);
        return new(db, _time, Options.Create(new SyncOptions { PageSize = pageSize }), settings);
    }

    private DateTimeOffset At(int minutesAgo) => _time.GetUtcNow().AddMinutes(-minutesAgo);

    private static SyncLogDto Log(string date, string habit, int value, DateTimeOffset at) =>
        new() { Date = date, HabitKey = habit, Value = value, UpdatedAt = at };

    private static SyncRequest Req(string? cursor = null, ProfileUpdate? profile = null, params SyncLogDto[] logs) =>
        new() { Cursor = cursor, TimeZone = "Africa/Cairo", Profile = profile, Logs = [.. logs] };

    private async Task<SyncResponse> Sync(Guid user, SyncRequest request, int pageSize = 1000)
    {
        var result = await Service(pageSize).SyncAsync(user, request, default);
        Assert.Equal(SyncStatus.Ok, result.Status);
        return result.Response!;
    }

    private static ProfileUpdate Profile(DateTimeOffset at, string name = "Ahmed", bool show = true, string[]? habits = null, int goal = 7, string? theme = null) => new()
    {
        DisplayName = name, AvatarKey = "av2", Governorate = "cairo", EnabledHabits = [.. habits ?? ["fajr", "quran"]],
        QuranGoal = goal, ShowOnLeaderboard = show, Theme = theme, UpdatedAt = at,
    };

    [Fact]
    public async Task New_rows_get_versions_one_to_n_and_the_cursor_is_n()
    {
        var r = await Sync(_alice, Req(null, null, Log("2026-12-16", "fajr", 2, At(5)), Log("2026-12-16", "dhuhr", 1, At(4)), Log("2026-12-15", "fajr", 1, At(3))));
        Assert.Equal("3", r.Cursor);
        Assert.False(r.HasMore);
        Assert.Equal(3, r.Logs.Count);
        using var db = new AppDbContext(_options);
        Assert.Equal([1L, 2L, 3L], db.DailyLogs.Where(l => l.UserId == _alice).Select(l => l.Version).AsEnumerable().Order().ToArray());
    }

    [Fact]
    public async Task The_same_request_twice_changes_nothing()
    {
        var request = Req(null, null, Log("2026-12-16", "fajr", 2, At(5)), Log("2026-12-16", "quran", 3, At(5)));
        var first = await Sync(_alice, request);
        var second = await Sync(_alice, request);
        Assert.Equal(first.Cursor, second.Cursor);
        Assert.Equal(2, second.Logs.Count);
        using var db = new AppDbContext(_options);
        Assert.Equal(2, db.DailyLogs.Count());
        Assert.Equal(2, db.Users.Single(u => u.Id == _alice).SyncVersion);
    }

    [Fact]
    public async Task Newer_wins_older_is_ignored_and_returned_equal_is_a_no_op()
    {
        await Sync(_alice, Req(null, null, Log("2026-12-16", "fajr", 1, At(10))));

        var newer = await Sync(_alice, Req("1", null, Log("2026-12-16", "fajr", 2, At(5))));
        Assert.Equal("2", newer.Cursor);
        Assert.Equal(2, Assert.Single(newer.Logs).Value);

        var older = await Sync(_alice, Req("2", null, Log("2026-12-16", "fajr", 0, At(20))));
        Assert.Equal("2", older.Cursor);
        var back = Assert.Single(older.Logs); // the winning server row comes back so the device converges
        Assert.Equal(2, back.Value);

        var equal = await Sync(_alice, Req("2", null, Log("2026-12-16", "fajr", 1, At(5))));
        Assert.Equal("2", equal.Cursor);
        using var db = new AppDbContext(_options);
        Assert.Equal(2, db.DailyLogs.Single().Value);
    }

    [Fact]
    public async Task In_one_batch_the_newest_duplicate_wins()
    {
        var r = await Sync(_alice, Req(null, null, Log("2026-12-16", "fajr", 2, At(2)), Log("2026-12-16", "fajr", 0, At(9))));
        Assert.Equal(2, Assert.Single(r.Logs).Value);
        Assert.Equal("1", r.Cursor);
    }

    [Fact]
    public async Task Paging_moves_the_cursor_without_missing_or_repeating_rows()
    {
        var logs = Enumerable.Range(0, 7).Select(i => Log("2026-12-16", HabitKeys.All[i], 1, At(5))).ToArray();
        await Sync(_alice, Req(null, null, logs), pageSize: 3);

        var seen = new List<string>();
        string? cursor = null;
        var calls = 0;
        bool more;
        do
        {
            var r = await Sync(_alice, Req(cursor), pageSize: 3);
            seen.AddRange(r.Logs.Select(l => l.HabitKey));
            cursor = r.Cursor;
            more = r.HasMore;
            calls++;
        } while (more && calls < 10);

        Assert.Equal(3, calls);
        Assert.Equal(7, seen.Distinct().Count());
        Assert.Equal(7, seen.Count);
    }

    [Fact]
    public async Task A_cursor_above_the_counter_means_a_full_resync()
    {
        await Sync(_alice, Req(null, null, Log("2026-12-16", "fajr", 2, At(5)), Log("2026-12-16", "dhuhr", 1, At(5))));
        var r = await Sync(_alice, Req("9999"));
        Assert.Equal(2, r.Logs.Count);
        Assert.Equal("2", r.Cursor);
    }

    [Fact]
    public async Task Rejected_rows_are_listed_and_the_rest_still_applies()
    {
        var r = await Sync(_alice, Req(null, null,
            Log("2026-12-16", "fajr", 2, At(5)),
            Log("2026-12-30", "fajr", 2, At(5)),
            Log("2026-12-16", "teleport", 1, At(5)),
            Log("2026-12-16", "dhuhr", 9, At(5)),
            Log("not-a-date", "asr", 1, At(5))));
        Assert.Equal(["window", "habit", "value", "window"], r.Rejected.Select(x => x.Reason).ToArray());
        Assert.Single(r.Logs);
    }

    [Fact]
    public async Task Users_stay_isolated()
    {
        await Sync(_alice, Req(null, null, Log("2026-12-16", "fajr", 2, At(5))));
        var bob = await Sync(_bob, Req(null, null, Log("2026-12-16", "fajr", 0, At(4))));
        Assert.Equal(0, Assert.Single(bob.Logs).Value);
        Assert.Equal("1", bob.Cursor);

        var alice = await Sync(_alice, Req(null));
        Assert.Equal(2, Assert.Single(alice.Logs).Value);
    }

    [Fact]
    public async Task Guest_merge_is_the_union_with_last_write_wins_per_key()
    {
        // Device A already synced three rows. A guest device now pushes overlapping rows plus new ones.
        await Sync(_alice, Req(null, null, Log("2026-12-15", "fajr", 2, At(60)), Log("2026-12-15", "dhuhr", 1, At(60)), Log("2026-12-16", "fajr", 1, At(5))));
        var merged = await Sync(_alice, Req(null, null,
            Log("2026-12-15", "fajr", 0, At(90)),   // older than the server: loses
            Log("2026-12-16", "fajr", 2, At(2)),    // newer: wins
            Log("2026-12-16", "asr", 1, At(2))));   // new key
        var byKey = merged.Logs.ToDictionary(l => (l.Date, l.HabitKey));
        Assert.Equal(4, byKey.Count);
        Assert.Equal(2, byKey[("2026-12-15", "fajr")].Value);
        Assert.Equal(1, byKey[("2026-12-15", "dhuhr")].Value);
        Assert.Equal(2, byKey[("2026-12-16", "fajr")].Value);
        Assert.Equal(1, byKey[("2026-12-16", "asr")].Value);
        Assert.Equal(merged.Logs.Count, merged.Logs.Select(l => (l.Date, l.HabitKey)).Distinct().Count());
    }

    [Fact]
    public async Task A_newer_profile_applies_and_replaces_the_habits()
    {
        var r = await Sync(_alice, Req(null, Profile(At(1))));
        Assert.False(r.ProfileRejected);
        Assert.Equal("Ahmed", r.Profile!.DisplayName);
        Assert.Equal(["fajr", "quran"], r.Profile.EnabledHabits);
        Assert.Equal(7, r.Profile.QuranGoal);
        Assert.Equal("light", r.Profile.Theme);

        var r2 = await Sync(_alice, Req(null, Profile(At(0), "Ahmed", true, ["dhuhr", "quran"], 3, "dark")));
        Assert.Equal(["dhuhr", "quran"], r2.Profile!.EnabledHabits);
        Assert.Equal(3, r2.Profile.QuranGoal);
        Assert.Equal("dark", r2.Profile.Theme);

        var r3 = await Sync(_alice, Req(null, Profile(At(10), "Older", true, ["dhuhr"], 3, "light")));
        Assert.Equal("dark", r3.Profile!.Theme);

        var r4 = await Sync(_alice, Req(null, Profile(At(-1), "Bad", theme: "neon")));
        Assert.True(r4.ProfileRejected);
        Assert.Equal("dark", r4.Profile!.Theme);
    }

    [Fact]
    public async Task An_older_profile_is_ignored()
    {
        await Sync(_alice, Req(null, Profile(At(1), "Newer")));
        var r = await Sync(_alice, Req(null, Profile(At(500), "Older")));
        Assert.Equal("Newer", r.Profile!.DisplayName);
    }

    [Fact]
    public async Task An_invalid_profile_is_rejected_but_the_logs_still_apply()
    {
        var bad = Profile(At(1), "Ahmed", habits: ["teleport"]);
        var r = await Sync(_alice, Req(null, bad, Log("2026-12-16", "fajr", 2, At(5))));
        Assert.True(r.ProfileRejected);
        Assert.Single(r.Logs);
        Assert.Equal("alice", r.Profile!.DisplayName);
    }

    [Fact]
    public async Task A_write_renews_the_concurrency_stamp_so_parallel_devices_conflict()
    {
        string StampOf() { using var db = new AppDbContext(_options); return db.Users.Single(u => u.Id == _alice).ConcurrencyStamp!; }
        var before = StampOf();
        await Sync(_alice, Req(null, null, Log("2026-12-16", "fajr", 2, At(5))));
        var after = StampOf();
        Assert.NotEqual(before, after);

        await Sync(_alice, Req("1")); // nothing to write: the stamp stays
        Assert.Equal(after, StampOf());

        // Two services (two devices) one after the other never share a version.
        await Sync(_alice, Req(null, null, Log("2026-12-16", "dhuhr", 1, At(4))));
        await Sync(_alice, Req(null, null, Log("2026-12-16", "asr", 1, At(3))));
        using var db = new AppDbContext(_options);
        Assert.Equal(3, db.DailyLogs.Select(l => l.Version).Distinct().Count());
    }

    [Fact]
    public async Task An_unknown_user_gets_no_user()
    {
        var result = await Service().SyncAsync(Guid.NewGuid(), Req(), default);
        Assert.Equal(SyncStatus.NoUser, result.Status);
    }
}
