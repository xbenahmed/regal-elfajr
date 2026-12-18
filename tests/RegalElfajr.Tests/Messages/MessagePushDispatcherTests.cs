using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Messages;
using RegalElfajr.Api.Features.Push;

namespace RegalElfajr.Tests.Messages;

public sealed class MessagePushDispatcherTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly AppDbContext _db;
    private readonly Guid _u1 = Guid.NewGuid();
    private readonly Guid _u2 = Guid.NewGuid();

    private sealed class FakeSender(Func<PushTarget, PushSendResult> answer) : IPushSender
    {
        public List<(PushTarget Target, PushMessage Message)> Sent { get; } = [];
        public Task<PushSendResult> SendAsync(PushTarget target, PushMessage message, CancellationToken ct)
        {
            Sent.Add((target, message));
            return Task.FromResult(answer(target));
        }
    }

    public MessagePushDispatcherTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.EnsureCreated();
        foreach (var (id, name) in new[] { (_u1, "u1"), (_u2, "u2") })
            _db.Users.Add(new AppUser { Id = id, UserName = name, NormalizedUserName = name.ToUpperInvariant(), Email = name + "@x.com", NormalizedEmail = name.ToUpperInvariant() + "@X.COM", DisplayName = name });
        _db.SaveChanges();
        Add("https://fcm.googleapis.com/1", _u1);
        Add("https://fcm.googleapis.com/2", _u2);
        Add("https://fcm.googleapis.com/anon", null);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private void Add(string endpoint, Guid? user)
    {
        _db.PushSubscriptions.Add(new PushSubscription
        {
            Id = Guid.NewGuid(), UserId = user, Endpoint = endpoint, EndpointHash = PushSubscriptionService.HashEndpoint(endpoint),
            P256dh = "p", Auth = "a", Governorate = "cairo", TimeZone = "Africa/Cairo", Digits = "ar", CreatedAt = DateTimeOffset.UtcNow, LastReminderAt = DateTimeOffset.UtcNow,
        });
        _db.SaveChanges();
    }

    private MessagePushDispatcher Make(FakeSender sender) => new(_db, sender,
        Options.Create(new PushOptions { PublicKey = "k", PrivateKey = "p", Subject = "mailto:a@b.c" }), NullLogger<MessagePushDispatcher>.Instance);

    [Fact]
    public async Task A_personal_message_goes_to_that_users_linked_subscriptions_only()
    {
        var sender = new FakeSender(_ => new PushSendResult(PushSendStatus.Sent));
        await Make(sender).DispatchAsync(new MessagePushJob([_u1]), default);
        Assert.Equal(["https://fcm.googleapis.com/1"], sender.Sent.Select(s => s.Target.Endpoint));
    }

    [Fact]
    public async Task A_broadcast_never_reaches_anonymous_subscriptions()
    {
        var sender = new FakeSender(_ => new PushSendResult(PushSendStatus.Sent));
        await Make(sender).DispatchAsync(new MessagePushJob(null), default);
        Assert.Equal(2, sender.Sent.Count);
        Assert.DoesNotContain(sender.Sent, s => s.Target.Endpoint.EndsWith("/anon"));
    }

    [Fact]
    public async Task The_payload_is_generic_with_the_messages_url_and_tag()
    {
        var sender = new FakeSender(_ => new PushSendResult(PushSendStatus.Sent));
        await Make(sender).DispatchAsync(new MessagePushJob([_u1]), default);
        var payload = sender.Sent.Single().Message.Payload;
        Assert.Contains("رسالة جديدة", payload);
        Assert.Contains("\"url\":\"/messages\"", payload);
        Assert.Contains("\"tag\":\"msg\"", payload);
    }

    [Fact]
    public async Task Gone_deletes_the_row_and_a_throwing_sender_does_not_stop_the_rest()
    {
        var calls = 0;
        var sender = new FakeSender(t => ++calls == 1 ? throw new InvalidOperationException("boom") : new PushSendResult(PushSendStatus.Gone));
        await Make(sender).DispatchAsync(new MessagePushJob(null), default);
        Assert.Equal(2, sender.Sent.Count);
        Assert.Equal(2, await _db.PushSubscriptions.CountAsync()); // one deleted (gone), the thrower and the anonymous one stay
    }
}
