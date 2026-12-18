using System.ComponentModel.DataAnnotations;

namespace RegalElfajr.Api.Features.Groups;

/// <summary>Body of <c>POST /api/groups</c> (self-serve group creation for any signed-in user).</summary>
public sealed class CreateSelfGroupRequest
{
    /// <summary>Group name, 2 to 60 characters.</summary>
    [Required]
    [StringLength(60, MinimumLength = 2)]
    public string Name { get; init; } = string.Empty;

    /// <summary>Group kind: <c>mosque</c>, <c>friends</c>, or <c>area</c>.</summary>
    [Required]
    [StringLength(16)]
    [RegularExpression("^(mosque|friends|area)$")]
    public string Kind { get; init; } = string.Empty;

    /// <summary>Optional free-text place, up to 80 characters.</summary>
    [StringLength(80)]
    public string? Place { get; init; }
}

/// <summary>Body of <c>POST /api/groups/join</c>.</summary>
public sealed class JoinGroupRequest
{
    /// <summary>Invite code as typed, e.g. <c>NOOR-7K2MQ</c>. Normalized on the server (case, spaces, O/I/L in the suffix).</summary>
    [Required]
    [StringLength(16)]
    public string Code { get; init; } = string.Empty;
}

/// <summary>
/// A group as a member sees it (<c>GET /api/groups/mine</c>, <c>POST /api/groups/join</c>).
/// These are the only fields a member gets: no member list and no per-member data.
/// </summary>
public sealed class MyGroupDto
{
    /// <summary>Group id.</summary>
    public Guid Id { get; init; }

    /// <summary>Group name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Group kind: <c>mosque</c>, <c>friends</c>, <c>area</c> or <c>other</c>.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Free-text place, or null.</summary>
    public string? Place { get; init; }

    /// <summary>Invite code, shown to members so they can share it.</summary>
    public string InviteCode { get; init; } = string.Empty;

    /// <summary>Number of active members.</summary>
    public int MemberCount { get; init; }

    /// <summary>Display names of the group's admins.</summary>
    public List<string> Admins { get; init; } = [];

    /// <summary>How many members logged a mosque Fajr today (aggregate only).</summary>
    public int FajrMosqueToday { get; init; }

    /// <summary>When the caller joined this group (UTC).</summary>
    public DateTimeOffset JoinedAt { get; init; }

    /// <summary>True when the caller is an admin of this group.</summary>
    public bool IsAdmin { get; init; }
}

/// <summary>Response of <c>GET /api/groups/mine</c>.</summary>
public sealed class MyGroupsResponse
{
    /// <summary>The caller's active groups.</summary>
    public List<MyGroupDto> Items { get; init; } = [];
}

/// <summary>
/// Response of <c>GET /api/groups/preview?code=</c>. Shown with the consent line before the user joins.
/// </summary>
public sealed class GroupPreviewDto
{
    /// <summary>Group name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Group kind: <c>mosque</c>, <c>friends</c>, <c>area</c> or <c>other</c>.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Free-text place, or null.</summary>
    public string? Place { get; init; }

    /// <summary>Number of active members.</summary>
    public int MemberCount { get; init; }

    /// <summary>Display names of the group's admins.</summary>
    public List<string> Admins { get; init; } = [];

    /// <summary>True when the caller is already a member.</summary>
    public bool AlreadyMember { get; init; }
}
