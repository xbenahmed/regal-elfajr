using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Domain.Prayer;
using RegalElfajr.Api.Features.Push;
using PrayerKind = RegalElfajr.Api.Domain.Prayer.Prayer;

namespace RegalElfajr.Tests.Push;

public class PushDispatcherTests
{
    private static readonly DateTimeOffset Fajr = PrayerCalculator.Compute(new DateOnly(2026, 12, 15), 30.0444, 31.2357).Fajr;
    private static readonly DateTimeOffset Due = Fajr.AddMinutes(-30);

    private sealed class FakeStore(List<ActiveSubscription> subs) : IPushSubscriptionStore
    {
        public List<SubscriptionOutcome> Applied { get; } = [];
        public bool ThrowOnLoad { get; set; }
        public Task<IReadOnlyList<ActiveSubscription>> LoadActiveAsync(CancellationToken ct) =>
            ThrowOnLoad ? throw new InvalidOperationException("db down") : Task.FromResult<IReadOnlyList<ActiveSubscription>>(subs);
        public Task ApplyAsync(IReadOnlyList<SubscriptionOutcome> outcomes, CancellationToken ct)
        {
            Applied.AddRange(outcomes);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSender(Func<PushTarget, Task<PushSendResult>> behaviour) : IPushSender
    {
        public List<(PushTarget Target, PushMessage Message)> Sent { get; } = [];
        public Task<PushSendResult> SendAsync(PushTarget target, PushMessage message, CancellationToken ct)
        {
            lock (Sent) Sent.Add((target, message));
            return behaviour(target);
        }
    }

    private static ActiveSubscription Sub(string endpoint = "e1", int failures = 0, string gov = "cairo") => new(
        Guid.NewGuid(), new PushTarget("https://fcm.googleapis.com/" + endpoint, "p", "a"), gov, "Africa/Cairo", "ar",
        new Dictionary<PrayerKind, int> { [PrayerKind.Fajr] = 30 }, false, null, Due.AddHours(-1), failures);

    private static PushDispatcher Dispatcher(FakeStore store, FakeSender sender, bool configured = true, int concurrency = 8,
        PrayerDayCache? cache = null)
    {
        var o = new PushOptions { MaxConcurrency = concurrency, SpreadMinutes = 0, MaxRetries = 0, RetryBaseDelayMs = 0 };
        if (configured) { o.PublicKey = "pub"; o.PrivateKey = "priv"; o.Subject = "mailto:dev@example.com"; }
        return new PushDispatcher(store, sender, cache ?? new PrayerDayCache(), new FakeTimeProvider(Due),
            Microsoft.Extensions.Options.Options.Create(o), NullLogger<PushDispatcher>.Instance);
    }

    private static FakeSender Always(PushSendStatus status, int? http = null) =>
        new(_ => Task.FromResult(new PushSendResult(status, http)));

    [Fact]
    public async Task Sent_resets_failures_and_saves_the_watermark()
    {
        var store = new FakeStore([Sub(failures: 2)]);
        var sender = Always(PushSendStatus.Sent, 201);
        var sent = await Dispatcher(store, sender).TickAsync(default);
        Assert.Equal(1, sent);
        var o = Assert.Single(store.Applied);
        Assert.Equal(0, o.FailureCount);
        Assert.Equal(Due, o.Watermark);
        Assert.False(o.Delete);
        var (_, message) = Assert.Single(sender.Sent);
        Assert.Equal("fajr-20261215", message.Topic);
        Assert.Contains("فاضل نص ساعة على الفجر", message.Payload);
    }

    [Theory]
    [InlineData(404)]
    [InlineData(410)]
    public async Task Gone_deletes_the_row(int http)
    {
        var store = new FakeStore([Sub()]);
        await Dispatcher(store, Always(PushSendStatus.Gone, http)).TickAsync(default);
        Assert.True(Assert.Single(store.Applied).Delete);
    }

    [Fact]
    public async Task Other_failures_count_and_save_the_watermark_without_retry()
    {
        var store = new FakeStore([Sub(failures: 1)]);
        var sender = Always(PushSendStatus.Failed, 500);
        Assert.Equal(0, await Dispatcher(store, sender).TickAsync(default));
        var o = Assert.Single(store.Applied);
        Assert.Equal(2, o.FailureCount);
        Assert.Equal(Due, o.Watermark);
        Assert.False(o.Delete);
        Assert.Single(sender.Sent);
    }

    [Fact]
    public async Task The_fifth_consecutive_failure_deletes_the_row()
    {
        var store = new FakeStore([Sub(failures: 4)]);
        await Dispatcher(store, Always(PushSendStatus.Failed, 503)).TickAsync(default);
        Assert.True(Assert.Single(store.Applied).Delete);
    }

    [Fact]
    public async Task A_throwing_sender_is_a_failure_and_does_not_escape()
    {
        var store = new FakeStore([Sub()]);
        var sender = new FakeSender(_ => throw new HttpRequestException("timeout"));
        var sent = await Dispatcher(store, sender).TickAsync(default);
        Assert.Equal(0, sent);
        Assert.Equal(1, Assert.Single(store.Applied).FailureCount);
    }

    [Fact]
    public async Task A_throwing_store_does_not_escape_the_tick()
    {
        var store = new FakeStore([Sub()]) { ThrowOnLoad = true };
        Assert.Equal(0, await Dispatcher(store, Always(PushSendStatus.Sent)).TickAsync(default));
    }

    [Fact]
    public async Task Concurrency_is_capped()
    {
        var subs = Enumerable.Range(0, 20).Select(i => Sub("e" + i)).ToList();
        int inFlight = 0, max = 0;
        var sender = new FakeSender(async _ =>
        {
            var now = Interlocked.Increment(ref inFlight);
            lock (subs) max = Math.Max(max, now);
            await Task.Delay(30);
            Interlocked.Decrement(ref inFlight);
            return new PushSendResult(PushSendStatus.Sent, 201);
        });
        var sent = await Dispatcher(new FakeStore(subs), sender, concurrency: 3).TickAsync(default);
        Assert.Equal(20, sent);
        Assert.InRange(max, 2, 3);
    }

    [Fact]
    public async Task Rows_in_the_same_group_compute_times_once()
    {
        var calls = new List<(string, DateOnly)>();
        var cache = new PrayerDayCache((g, d) =>
        {
            lock (calls) calls.Add((g, d));
            var gov = Governorates.Find(g)!;
            return PrayerCalculator.Compute(d, gov.Lat, gov.Lng);
        });
        var store = new FakeStore([Sub("a"), Sub("b"), Sub("c")]);
        await Dispatcher(store, Always(PushSendStatus.Sent), cache: cache).TickAsync(default);
        Assert.Equal(calls.Count, calls.Distinct().Count());
        Assert.True(calls.Count <= 3);
    }

    [Fact]
    public async Task Not_configured_sends_nothing()
    {
        var store = new FakeStore([Sub()]);
        var sender = Always(PushSendStatus.Sent);
        Assert.Equal(0, await Dispatcher(store, sender, configured: false).TickAsync(default));
        Assert.Empty(sender.Sent);
        Assert.Empty(store.Applied);
    }
}
