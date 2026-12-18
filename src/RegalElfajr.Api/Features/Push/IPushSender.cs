namespace RegalElfajr.Api.Features.Push;

public enum PushSendStatus { Sent, Gone, Failed }

/// <summary>Outcome of one send. <see cref="HttpStatus"/> is null for timeouts and other exceptions.</summary>
public sealed record PushSendResult(PushSendStatus Status, int? HttpStatus = null);

/// <summary>Where to send: the browser's push endpoint and keys.</summary>
public sealed record PushTarget(string Endpoint, string P256dh, string Auth);

/// <summary>What to send: the JSON payload, how long the push service may hold it, and the replace-topic.</summary>
public sealed record PushMessage(string Payload, TimeSpan Ttl, string Topic);

public interface IPushSender
{
    Task<PushSendResult> SendAsync(PushTarget target, PushMessage message, CancellationToken ct);
}
