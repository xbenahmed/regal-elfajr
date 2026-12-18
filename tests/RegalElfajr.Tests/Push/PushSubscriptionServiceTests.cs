using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Features.Push;

namespace RegalElfajr.Tests.Push;

public sealed class PushSubscriptionServiceTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero));
    private readonly AppDbContext _db;
    private readonly PushSubscriptionService _svc;

    public PushSubscriptionServiceTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.EnsureCreated();
        _svc = new PushSubscriptionService(_db, _time, new MemoryCache(new MemoryCacheOptions()));
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static readonly string P256 = B64(new byte[] { 4 }.Concat(Enumerable.Repeat((byte)1, 64)).ToArray());
    private static readonly string Auth1 = B64(Enumerable.Repeat((byte)2, 16).ToArray());
    private static readonly string Auth2 = B64(Enumerable.Repeat((byte)3, 16).ToArray());
    private const string Endpoint = "https://fcm.googleapis.com/fcm/send/abc";

    private static PushSubscriptionRequest Req(string auth = "", int? fajr = 30, bool log = false, string endpoint = Endpoint) => new()
    {
        Endpoint = endpoint,
        Keys = new PushKeysDto { P256dh = P256, Auth = auth.Length == 0 ? Auth1 : auth },
        Governorate = "cairo",
        TimeZone = "Africa/Cairo",
        Digits = "ar",
        Reminders = new RemindersDto { Fajr = fajr },
        FajrLogReminder = log,
    };

    [Fact]
    public async Task Upsert_creates_then_updates_one_row_and_never_moves_the_watermark()
    {
        Assert.Equal(UpsertOutcome.Created, await _svc.UpsertAsync(Req()));
        var created = await _db.PushSubscriptions.AsNoTracking().SingleAsync();
        Assert.Equal(created.CreatedAt, created.LastReminderAt);
        Assert.Equal((short)30, created.FajrMinutes);

        _time.Advance(TimeSpan.FromHours(3));
        Assert.Equal(UpsertOutcome.Updated, await _svc.UpsertAsync(Req(fajr: 15, log: true)));
        var updated = await _db.PushSubscriptions.AsNoTracking().SingleAsync();
        Assert.Equal((short)15, updated.FajrMinutes);
        Assert.True(updated.FajrLogReminder);
        Assert.Equal(created.LastReminderAt, updated.LastReminderAt);
        Assert.True(updated.UpdatedAt > created.UpdatedAt);
    }

    [Fact]
    public async Task Another_auth_for_a_stored_endpoint_is_a_conflict()
    {
        await _svc.UpsertAsync(Req());
        Assert.Equal(UpsertOutcome.Conflict, await _svc.UpsertAsync(Req(auth: Auth2)));
        Assert.Equal(Auth1, (await _db.PushSubscriptions.AsNoTracking().SingleAsync()).Auth);
    }

    [Fact]
    public async Task Unsubscribe_needs_the_right_auth()
    {
        await _svc.UpsertAsync(Req());
        await _svc.UnsubscribeAsync(Endpoint, Auth2);
        Assert.Equal(1, await _db.PushSubscriptions.CountAsync());
        await _svc.UnsubscribeAsync(Endpoint, Auth1);
        Assert.Equal(0, await _db.PushSubscriptions.CountAsync());
    }

    [Fact]
    public async Task Fajr_logged_is_auth_checked_date_windowed_and_leaves_the_watermark_alone()
    {
        await _svc.UpsertAsync(Req(log: true));
        var before = await _db.PushSubscriptions.AsNoTracking().SingleAsync();

        await _svc.SetFajrLoggedAsync(Endpoint, Auth2, new DateOnly(2026, 12, 15), true); // wrong auth
        Assert.Null((await _db.PushSubscriptions.AsNoTracking().SingleAsync()).FajrLoggedOn);

        await _svc.SetFajrLoggedAsync(Endpoint, Auth1, new DateOnly(2026, 12, 25), true); // far away date
        Assert.Null((await _db.PushSubscriptions.AsNoTracking().SingleAsync()).FajrLoggedOn);

        await _svc.SetFajrLoggedAsync(Endpoint, Auth1, new DateOnly(2026, 12, 15), true);
        var logged = await _db.PushSubscriptions.AsNoTracking().SingleAsync();
        Assert.Equal(new DateOnly(2026, 12, 15), logged.FajrLoggedOn);
        Assert.Equal(before.LastReminderAt, logged.LastReminderAt);

        await _svc.SetFajrLoggedAsync(Endpoint, Auth1, new DateOnly(2026, 12, 14), false); // different date: no change
        Assert.Equal(new DateOnly(2026, 12, 15), (await _db.PushSubscriptions.AsNoTracking().SingleAsync()).FajrLoggedOn);

        await _svc.SetFajrLoggedAsync(Endpoint, Auth1, new DateOnly(2026, 12, 15), false);
        Assert.Null((await _db.PushSubscriptions.AsNoTracking().SingleAsync()).FajrLoggedOn);
    }

    [Fact]
    public async Task Test_quota_is_three_per_ten_minutes_per_endpoint()
    {
        await _svc.UpsertAsync(Req());
        Assert.True(_svc.TryTakeTestQuota(Endpoint));
        Assert.True(_svc.TryTakeTestQuota(Endpoint));
        Assert.True(_svc.TryTakeTestQuota(Endpoint));
        Assert.False(_svc.TryTakeTestQuota(Endpoint));
        Assert.True(_svc.TryTakeTestQuota(Endpoint + "2"));
    }

    [Fact]
    public async Task FindAuthed_requires_matching_auth()
    {
        await _svc.UpsertAsync(Req());
        Assert.NotNull(await _svc.FindAuthedAsync(Endpoint, Auth1));
        Assert.Null(await _svc.FindAuthedAsync(Endpoint, Auth2));
        Assert.Null(await _svc.FindAuthedAsync(Endpoint + "x", Auth1));
    }
}
