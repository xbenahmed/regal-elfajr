using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Push;
using PrayerKind = RegalElfajr.Api.Domain.Prayer.Prayer;

namespace RegalElfajr.Tests.Push;

public sealed class EfPushSubscriptionStoreTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly AppDbContext _db;

    public EfPushSubscriptionStoreTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.EnsureCreated();
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private PushSubscription Add(short? fajr, bool log = false)
    {
        var now = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);
        var row = new PushSubscription
        {
            Id = Guid.NewGuid(), Endpoint = "https://fcm.googleapis.com/x" + Guid.NewGuid(), EndpointHash = Guid.NewGuid().ToByteArray().Concat(new byte[16]).ToArray(),
            P256dh = "p", Auth = "a", Governorate = "cairo", TimeZone = "Africa/Cairo", Digits = "ar",
            FajrMinutes = fajr, FajrLogReminder = log, CreatedAt = now, UpdatedAt = now, LastReminderAt = now,
        };
        _db.PushSubscriptions.Add(row);
        _db.SaveChanges();
        return row;
    }

    [Fact]
    public async Task Loads_only_rows_with_a_reminder_on()
    {
        Add(30); Add(null); Add(null, log: true);
        var active = await new EfPushSubscriptionStore(_db).LoadActiveAsync(default);
        Assert.Equal(2, active.Count);
        Assert.Contains(active, a => a.Minutes.TryGetValue(PrayerKind.Fajr, out var m) && m == 30);
    }

    [Fact]
    public async Task Apply_touches_only_the_watermark_and_failure_count_or_deletes()
    {
        var keep = Add(30);
        var drop = Add(15);
        var wm = new DateTimeOffset(2026, 12, 15, 3, 0, 0, TimeSpan.Zero);
        await new EfPushSubscriptionStore(_db).ApplyAsync(
            [new SubscriptionOutcome(keep.Id, wm, 2, false), new SubscriptionOutcome(drop.Id, wm, 0, true)], default);

        var rows = await _db.PushSubscriptions.AsNoTracking().ToListAsync();
        var row = Assert.Single(rows);
        Assert.Equal(keep.Id, row.Id);
        Assert.Equal(wm, row.LastReminderAt);
        Assert.Equal(2, row.FailureCount);
        Assert.Equal((short)30, row.FajrMinutes);
        Assert.Equal("a", row.Auth);
    }
}
