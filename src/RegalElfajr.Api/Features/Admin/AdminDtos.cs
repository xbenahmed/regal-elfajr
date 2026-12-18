using System.ComponentModel.DataAnnotations;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>Capability flags returned to the admin shell without naming internal roles.</summary>
public sealed class AdminCapabilitiesDto
{
    public bool Broadcast { get; init; }
    public bool ManageTemplates { get; init; }
    public bool ManageAllGroups { get; init; }
    public bool ManageUsers { get; init; }
    public bool ManageReports { get; init; }
    public bool ManageSettings { get; init; }
}

/// <summary>Response of <c>GET /api/admin/me</c>.</summary>
public sealed class AdminMeDto
{
    /// <summary>Capability flags granted to the caller.</summary>
    public AdminCapabilitiesDto Capabilities { get; init; } = new();

    /// <summary>Display name of the caller.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Groups in the caller's scope.</summary>
    public List<AdminGroupRef> Groups { get; init; } = [];
}

/// <summary>A group reference used in admin responses.</summary>
public sealed class AdminGroupRef
{
    /// <summary>Group id.</summary>
    public Guid Id { get; init; }

    /// <summary>Group name.</summary>
    public string Name { get; init; } = string.Empty;
}

/// <summary>
/// Response of <c>GET /api/admin/overview</c>. Every number counts only visible members and visible logs.
/// </summary>
public sealed class OverviewDto
{
    /// <summary>Server "today" (Africa/Cairo date).</summary>
    public DateOnly Today { get; init; }

    /// <summary>Members who logged a mosque Fajr today.</summary>
    public int FajrMosqueToday { get; init; }

    /// <summary>Members who logged a home Fajr today.</summary>
    public int FajrHomeToday { get; init; }

    /// <summary>Members with at least one log in the last 7 days (today included).</summary>
    public int ActiveUsers7d { get; init; }

    /// <summary>Visible members in total.</summary>
    public int TotalUsers { get; init; }

    /// <summary>Visible members who joined within the requested range.</summary>
    public int NewInRange { get; init; }

    /// <summary>Mosque Fajr rate in the range, or null when there is no data.</summary>
    public double? MosqueRate { get; init; }

    /// <summary>Visible members with no visible log in the last 3 days.</summary>
    public int InactiveCount { get; init; }

    /// <summary>Exactly 30 daily points ending today, zeros included.</summary>
    public List<SeriesPointDto> Series { get; init; } = [];
}

/// <summary>One day of the overview series.</summary>
public sealed class SeriesPointDto
{
    /// <summary>Calendar date.</summary>
    public DateOnly Date { get; init; }

    /// <summary>Members who logged a mosque Fajr that day.</summary>
    public int FajrMosque { get; init; }
}

/// <summary>One row of the admin users table.</summary>
public sealed class AdminUserRow
{
    /// <summary>User id.</summary>
    public Guid Id { get; init; }

    /// <summary>Display name.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Preset avatar id: <c>av1</c> to <c>av5</c>.</summary>
    public string AvatarKey { get; init; } = string.Empty;

    /// <summary>Login email. Set for the SuperAdmin only; null for group admins.</summary>
    public string? Email { get; init; }

    /// <summary>Names of the groups in the caller's scope that the member belongs to.</summary>
    public List<string> Groups { get; init; } = [];

    /// <summary>Governorate id, or null.</summary>
    public string? Governorate { get; init; }

    /// <summary>Current streak (clipped at the visible start for group admins).</summary>
    public int CurrentStreak { get; init; }

    /// <summary>Mosque Fajr days in the requested range.</summary>
    public int FajrMosqueDays { get; init; }

    /// <summary>Days of the requested range the member was visible.</summary>
    public int DaysInRange { get; init; }

    /// <summary>Date of the last visible log, or null when never logged.</summary>
    public DateOnly? LastLogDate { get; init; }

    /// <summary>Status: <c>active</c> or <c>stopped</c>.</summary>
    public string Status { get; init; } = string.Empty;
}

/// <summary>A page of results with paging metadata.</summary>
/// <typeparam name="T">Row type.</typeparam>
public sealed class PagedResponse<T>
{
    /// <summary>Rows on this page.</summary>
    public List<T> Items { get; init; } = [];

    /// <summary>Total rows across all pages.</summary>
    public int Total { get; init; }

    /// <summary>Current page, starting at 1.</summary>
    public int Page { get; init; }

    /// <summary>Rows per page.</summary>
    public int PageSize { get; init; }
}

/// <summary>Response of <c>GET /api/admin/users/{id}/report</c>.</summary>
public sealed class UserReportDto
{
    /// <summary>The member, with only the groups in the caller's scope.</summary>
    public ReportUserDto User { get; init; } = new();

    /// <summary>First day the caller may see (the join date for group admins).</summary>
    public DateOnly? VisibleFrom { get; init; }

    /// <summary>Visible logs in the requested range.</summary>
    public List<ReportLogDto> Logs { get; init; } = [];

    /// <summary>Current streak, clipped at the visible start.</summary>
    public int CurrentStreak { get; init; }

    /// <summary>Date of the last visible log, or null.</summary>
    public DateOnly? LastLogDate { get; init; }
}

/// <summary>The member block of a user report.</summary>
public sealed class ReportUserDto
{
    /// <summary>User id.</summary>
    public Guid Id { get; init; }

    /// <summary>Display name.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Preset avatar id.</summary>
    public string AvatarKey { get; init; } = string.Empty;

    /// <summary>Login email. Set for the SuperAdmin only; null for group admins.</summary>
    public string? Email { get; init; }

    /// <summary>Governorate id, or null.</summary>
    public string? Governorate { get; init; }

    /// <summary>Names of the groups in the caller's scope.</summary>
    public List<string> Groups { get; init; } = [];

    /// <summary>Daily Quran goal in pages.</summary>
    public int QuranGoal { get; init; }

    /// <summary>Enabled habit keys.</summary>
    public List<string> EnabledHabits { get; init; } = [];
}

/// <summary>One visible log row of a user report.</summary>
public sealed class ReportLogDto
{
    /// <summary>Local calendar date of the log.</summary>
    public DateOnly Date { get; init; }

    /// <summary>Habit key, e.g. <c>fajr</c>.</summary>
    public string HabitKey { get; init; } = string.Empty;

    /// <summary>Logged value.</summary>
    public int Value { get; init; }
}

/// <summary>One row of the inactive list (<c>GET /api/admin/inactive</c>).</summary>
public sealed class InactiveRow
{
    /// <summary>User id.</summary>
    public Guid Id { get; init; }

    /// <summary>Display name.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Preset avatar id.</summary>
    public string AvatarKey { get; init; } = string.Empty;

    /// <summary>Names of the groups in the caller's scope.</summary>
    public List<string> Groups { get; init; } = [];

    /// <summary>Date of the last visible log, or null when never logged.</summary>
    public DateOnly? LastLogDate { get; init; }

    /// <summary>Days since the last visible log, or null when never logged.</summary>
    public int? DaysSince { get; init; }
}

/// <summary>Response of <c>GET /api/admin/inactive</c>.</summary>
public sealed class InactiveResponse
{
    /// <summary>Inactive members, at most 500, sorted by days since last log (desc), never-logged first.</summary>
    public List<InactiveRow> Items { get; init; } = [];

    /// <summary>Total inactive members, which can be more than the returned items.</summary>
    public int Total { get; init; }
}

/// <summary>
/// Body of <c>POST /api/admin/messages</c>. Target is <c>users</c> (one row per id), <c>group</c>
/// (one row) or <c>all</c> (SuperAdmin only). Sending is all-or-nothing.
/// </summary>
public sealed class SendMessageRequest
{
    /// <summary>Target: <c>users</c>, <c>group</c> or <c>all</c>.</summary>
    [Required]
    [StringLength(8)]
    [RegularExpression("^(users|group|all)$")]
    public string Target { get; init; } = string.Empty;

    /// <summary>Recipient user ids (1 to 500, distinct) when the target is <c>users</c>.</summary>
    [MaxLength(500)]
    public List<Guid> UserIds { get; init; } = [];

    /// <summary>Group id when the target is <c>group</c>.</summary>
    public Guid? GroupId { get; init; }

    /// <summary>Message kind: <c>admin</c> or <c>encouragement</c>.</summary>
    [Required]
    [StringLength(16)]
    [RegularExpression("^(admin|encouragement)$")]
    public string Kind { get; init; } = string.Empty;

    /// <summary>Optional title, up to 80 characters.</summary>
    [StringLength(80)]
    public string? Title { get; init; }

    /// <summary>Plain-text body, 1 to 500 characters.</summary>
    [Required]
    [StringLength(500, MinimumLength = 1)]
    public string Body { get; init; } = string.Empty;
}

/// <summary>Response of <c>POST /api/admin/messages</c> (201).</summary>
public sealed class SendMessageResponse
{
    /// <summary>Number of message rows stored.</summary>
    public int Messages { get; init; }

    /// <summary>Number of people who will receive the messages.</summary>
    public int Recipients { get; init; }
}

/// <summary>One sent message in the admin's sent list.</summary>
public sealed class SentMessageDto
{
    /// <summary>Message id.</summary>
    public long Id { get; init; }

    /// <summary>Target: <c>user</c>, <c>group</c> or <c>all</c>.</summary>
    public string Target { get; init; } = string.Empty;

    /// <summary>Recipient display name for a user target, or null.</summary>
    public string? ToName { get; init; }

    /// <summary>Group name for a group target, or null.</summary>
    public string? GroupName { get; init; }

    /// <summary>Message kind: <c>admin</c> or <c>encouragement</c>.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Optional title.</summary>
    public string? Title { get; init; }

    /// <summary>Plain-text body.</summary>
    public string Body { get; init; } = string.Empty;

    /// <summary>When the message was sent (UTC).</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Display name of the sender.</summary>
    public string FromName { get; init; } = string.Empty;

    /// <summary>How many recipients have read it so far.</summary>
    public int ReadCount { get; init; }
}

/// <summary>A group as the admin screens show it.</summary>
public sealed class AdminGroupDto
{
    /// <summary>Group id.</summary>
    public Guid Id { get; init; }

    /// <summary>Group name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Group kind: <c>mosque</c>, <c>friends</c>, <c>area</c> or <c>other</c>.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Free-text place, or null.</summary>
    public string? Place { get; init; }

    /// <summary>Current invite code.</summary>
    public string InviteCode { get; init; } = string.Empty;

    /// <summary>False when the group is soft-deactivated.</summary>
    public bool IsActive { get; init; }

    /// <summary>How many top members get congratulations (M4).</summary>
    public int CongratsTopN { get; init; }

    /// <summary>Number of active members.</summary>
    public int MemberCount { get; init; }

    /// <summary>Admins of the group.</summary>
    public List<GroupAdminRef> Admins { get; init; } = [];

    /// <summary>Mosque Fajr rate of the group, or null when there is no data.</summary>
    public double? MosqueRate { get; init; }

    /// <summary>Display name of the creator (SuperAdmin only; null when unknown or for regular group admins).</summary>
    public string? CreatedByName { get; init; }

    /// <summary>When the group was created (UTC).</summary>
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>An admin shown on a group card.</summary>
public sealed class GroupAdminRef
{
    /// <summary>User id.</summary>
    public Guid Id { get; init; }

    /// <summary>Display name.</summary>
    public string DisplayName { get; init; } = string.Empty;
}

/// <summary>Response of <c>GET /api/admin/groups</c>.</summary>
public sealed class AdminGroupsResponse
{
    /// <summary>Groups in the caller's scope.</summary>
    public List<AdminGroupDto> Items { get; init; } = [];

    /// <summary>Users in no active group (PRD S4). Set for the SuperAdmin only, otherwise null.</summary>
    public int? UngroupedCount { get; init; }
}

/// <summary>Body of <c>POST /api/admin/groups</c> (SuperAdmin only).</summary>
public sealed class CreateGroupRequest
{
    /// <summary>Group name, 2 to 60 characters.</summary>
    [Required]
    [StringLength(60, MinimumLength = 2)]
    public string Name { get; init; } = string.Empty;

    /// <summary>Group kind: <c>mosque</c>, <c>friends</c>, <c>area</c> or <c>other</c>.</summary>
    [Required]
    [StringLength(16)]
    [RegularExpression("^(mosque|friends|area|other)$")]
    public string Kind { get; init; } = string.Empty;

    /// <summary>Free-text place, up to 80 characters.</summary>
    [StringLength(80)]
    public string? Place { get; init; }

    /// <summary>Invite code prefix, 2 to 6 Latin letters. Defaults to <c>FJR</c> when omitted.</summary>
    [StringLength(6, MinimumLength = 2)]
    [RegularExpression("^[A-Za-z]{2,6}$")]
    public string? CodePrefix { get; init; }

    /// <summary>How many top members get congratulations, 1 to 100.</summary>
    [Range(1, 100)]
    public int CongratsTopN { get; init; } = 10;
}

/// <summary>Body of <c>PUT /api/admin/groups/{id}</c> (SuperAdmin only).</summary>
public sealed class UpdateGroupRequest
{
    /// <summary>Group name, 2 to 60 characters.</summary>
    [Required]
    [StringLength(60, MinimumLength = 2)]
    public string Name { get; init; } = string.Empty;

    /// <summary>Group kind: <c>mosque</c>, <c>friends</c>, <c>area</c> or <c>other</c>.</summary>
    [Required]
    [StringLength(16)]
    [RegularExpression("^(mosque|friends|area|other)$")]
    public string Kind { get; init; } = string.Empty;

    /// <summary>Free-text place, up to 80 characters.</summary>
    [StringLength(80)]
    public string? Place { get; init; }

    /// <summary>False soft-deactivates the group.</summary>
    public bool IsActive { get; init; }

    /// <summary>How many top members get congratulations, 1 to 100.</summary>
    [Range(1, 100)]
    public int CongratsTopN { get; init; }
}

/// <summary>Response of <c>POST /api/admin/groups/{id}/regenerate-code</c>.</summary>
public sealed class InviteCodeResponse
{
    /// <summary>The new invite code. The old one stops working at once.</summary>
    public string InviteCode { get; init; } = string.Empty;
}

/// <summary>One admin account row (SuperAdmin only).</summary>
public sealed class AdminAccountRow
{
    /// <summary>User id.</summary>
    public Guid Id { get; init; }

    /// <summary>Display name.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Login email.</summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>Role: <c>SuperAdmin</c> or <c>Admin</c>.</summary>
    public string Role { get; init; } = string.Empty;

    /// <summary>Groups this admin manages.</summary>
    public List<AdminGroupRef> Groups { get; init; } = [];

    /// <summary>Last seen time (UTC), or null.</summary>
    public DateTimeOffset? LastSeenAt { get; init; }
}

/// <summary>Response of <c>GET /api/admin/admins</c>.</summary>
public sealed class AdminAccountsResponse
{
    /// <summary>All admin accounts.</summary>
    public List<AdminAccountRow> Items { get; init; } = [];
}

/// <summary>Body of <c>POST /api/admin/admins</c> (SuperAdmin only).</summary>
public sealed class AddAdminRequest
{
    /// <summary>Login email of the user to promote, or of the new account to create.</summary>
    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; init; } = string.Empty;

    /// <summary>Display name for a new account, 2 to 40 characters. Optional.</summary>
    [StringLength(40, MinimumLength = 2)]
    public string? DisplayName { get; init; }

    /// <summary>Groups to assign, 0 to 50 ids.</summary>
    [MaxLength(50)]
    public List<Guid> GroupIds { get; init; } = [];
}

/// <summary>
/// Response of <c>POST /api/admin/admins</c>. <c>TemporaryPassword</c> is set only when a new account was created (201).
/// </summary>
public sealed class AddAdminResponse
{
    /// <summary>The admin account.</summary>
    public AdminAccountRow Admin { get; init; } = new();

    /// <summary>Temporary password, shown once, only for a newly created account.</summary>
    public string? TemporaryPassword { get; init; }
}

/// <summary>Body of <c>PUT /api/admin/admins/{id}/groups</c> (SuperAdmin only).</summary>
public sealed class AdminGroupsRequest
{
    /// <summary>The complete new set of managed groups, 0 to 50 ids.</summary>
    [MaxLength(50)]
    public List<Guid> GroupIds { get; init; } = [];
}
