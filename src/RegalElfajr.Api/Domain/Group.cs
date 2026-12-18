namespace RegalElfajr.Api.Domain;

/// <summary>A group of members (a mosque, friends...). Soft-deactivated, never deleted.</summary>
public class Group
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public GroupKind Kind { get; set; }

    public string? Place { get; set; }

    /// <summary>Unique join code, <c>PREFIX-XXXXX</c>.</summary>
    public string InviteCode { get; set; } = string.Empty;

    /// <summary>How many top members get a congratulation (M4).</summary>
    public int CongratsTopN { get; set; } = 10;

    /// <summary>An inactive group cannot be joined and leaves every scope; reactivating restores it.</summary>
    public bool IsActive { get; set; } = true;

    public Guid? CreatedById { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A user in a group. <see cref="JoinedOn"/> (Cairo date) bounds what a group admin may see of their logs.</summary>
public class GroupMember
{
    public Guid GroupId { get; set; }

    public Guid UserId { get; set; }

    public DateTimeOffset JoinedAt { get; set; }

    public DateOnly JoinedOn { get; set; }
}

/// <summary>A user who administers a group (together with the <c>Admin</c> role).</summary>
public class GroupAdmin
{
    public Guid GroupId { get; set; }

    public Guid UserId { get; set; }
}

/// <summary>
/// A message. <c>ToUserId</c> set = one person; <c>GroupId</c> set = a group; both null = a broadcast (super admin only).
/// </summary>
public class Message
{
    public long Id { get; set; }

    public Guid? ToUserId { get; set; }

    public Guid? GroupId { get; set; }

    public MessageKind Kind { get; set; }

    public string? Title { get; set; }

    /// <summary>Plain text, 1–500 characters.</summary>
    public string Body { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedById { get; set; }

    /// <summary>True for SuperAdmin/system messages so sender always displays strictly as «رجال الفجر».</summary>
    public bool IsSystemMessage { get; set; }
}

public class MessageRead
{
    public long MessageId { get; set; }

    public Guid UserId { get; set; }

    public DateTimeOffset ReadAt { get; set; }
}
