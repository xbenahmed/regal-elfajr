using System.ComponentModel.DataAnnotations;

namespace RegalElfajr.Api.Features.Messages;

/// <summary>
/// Response of <c>GET /api/messages</c>: the last 60 days, at most 50 messages, newest first.
/// </summary>
public sealed class InboxResponse
{
    /// <summary>Number of unread messages in the inbox.</summary>
    public int Unread { get; init; }

    /// <summary>Inbox messages, newest first.</summary>
    public List<InboxMessageDto> Items { get; init; } = [];
}

/// <summary>One message in the caller's inbox.</summary>
public sealed class InboxMessageDto
{
    /// <summary>Message id (used by <c>POST /api/messages/read</c>).</summary>
    public long Id { get; init; }

    /// <summary>Message kind: <c>admin</c>, <c>encouragement</c> or <c>congrats</c>.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Optional title, up to 80 characters.</summary>
    public string? Title { get; init; }

    /// <summary>Plain-text body, 1 to 500 characters. Rendered with interpolation only.</summary>
    public string Body { get; init; } = string.Empty;

    /// <summary>When the message was sent (UTC).</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Display name of the sender, or null.</summary>
    public string? FromName { get; init; }

    /// <summary>The group the message belongs to, or null for a personal or broadcast message.</summary>
    public MessageGroupRef? Group { get; init; }

    /// <summary>True when the caller has read the message.</summary>
    public bool Read { get; init; }
}

/// <summary>Group reference attached to a group message.</summary>
public sealed class MessageGroupRef
{
    /// <summary>Group id.</summary>
    public Guid Id { get; init; }

    /// <summary>Group name.</summary>
    public string Name { get; init; } = string.Empty;
}

/// <summary>
/// Body of <c>POST /api/messages/read</c>. Marks the listed messages as read in one batch call.
/// Ids the caller cannot see are ignored.
/// </summary>
public sealed class ReadMessagesRequest
{
    /// <summary>Message ids to mark as read, at most 100.</summary>
    [MaxLength(100)]
    public List<long> Ids { get; init; } = [];
}
