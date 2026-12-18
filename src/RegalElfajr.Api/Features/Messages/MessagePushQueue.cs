using System.Threading.Channels;

namespace RegalElfajr.Api.Features.Messages;

/// <summary>Who to notify: these users, or (null) every account-linked subscription.</summary>
public sealed record MessagePushJob(IReadOnlyList<Guid>? UserIds);

/// <summary>Bounded in-memory queue between the request (which must never wait for pushes) and the sender.</summary>
public sealed class MessagePushQueue(ILogger<MessagePushQueue> log)
{
    private readonly Channel<MessagePushJob> _channel = Channel.CreateBounded<MessagePushJob>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public ChannelReader<MessagePushJob> Reader => _channel.Reader;

    public event Action<MessagePushJob>? Enqueued;

    public void Enqueue(MessagePushJob job)
    {
        Enqueued?.Invoke(job);
        if (!_channel.Writer.TryWrite(job)) log.LogWarning("Message push queue is full; a notification was dropped (the inbox still has the message).");
    }
}
