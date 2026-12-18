using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>
/// What the signed-in admin may see, read from the DATABASE (never from cookie role claims, which go stale after a
/// promote or demote). <see cref="GroupIds"/> are the active groups he manages; the super admin sees everything.
/// </summary>
public sealed record AdminScope(Guid UserId, bool IsSuperAdmin, IReadOnlySet<Guid> GroupIds)
{
    public bool IsAdmin => IsSuperAdmin || GroupIds.Count > 0;

    public static AdminScope None(Guid userId) => new(userId, false, new HashSet<Guid>());
}

public interface IGroupScope
{
    /// <summary>The scope of the current request's user (memoized per request).</summary>
    Task<AdminScope> CurrentAsync(CancellationToken ct = default);

    Task<AdminScope> ForUserAsync(Guid userId, CancellationToken ct = default);
}

public sealed class GroupScope(AppDbContext db, IHttpContextAccessor accessor) : IGroupScope
{
    private AdminScope? _current;

    public async Task<AdminScope> CurrentAsync(CancellationToken ct = default)
    {
        if (_current is not null) return _current;
        var raw = accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return _current = Guid.TryParse(raw, out var id) ? await ForUserAsync(id, ct) : AdminScope.None(Guid.Empty);
    }

    public async Task<AdminScope> ForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var roles = await (from ur in db.UserRoles
                           join r in db.Roles on ur.RoleId equals r.Id
                           where ur.UserId == userId
                           select r.Name).ToListAsync(ct);
        var isSuper = roles.Contains(AppRoles.SuperAdmin);
        var groups = new HashSet<Guid>();
        if (roles.Contains(AppRoles.Admin))
        {
            groups.UnionWith(await (from ga in db.GroupAdmins
                                    join g in db.Groups on ga.GroupId equals g.Id
                                    where ga.UserId == userId && g.IsActive
                                    select g.Id).ToListAsync(ct));
        }
        return new AdminScope(userId, isSuper, groups);
    }
}

public enum ScopeKind { All, Group, Ungrouped }

public readonly record struct ScopeFilter(ScopeKind Kind, Guid? GroupId = null)
{
    public static readonly ScopeFilter All = new(ScopeKind.All);
}

/// <summary>A user the admin may see, with the first day of his logs the admin may see (null = unrestricted).</summary>
public sealed class VisibleMember
{
    public Guid UserId { get; init; }

    public DateOnly? VisibleFrom { get; init; }
}

/// <summary>
/// EVERY admin query starts here, never from <c>db.Users</c> or <c>db.DailyLogs</c> directly.
/// </summary>
public static class ScopeQueries
{
    /// <summary>Parses <c>?groupId=</c>. Returns an error code (<c>out_of_scope</c> or <c>invalid_input</c>) when not allowed.</summary>
    public static (ScopeFilter? Filter, string? Error) Resolve(AdminScope scope, string? groupId)
    {
        if (string.IsNullOrEmpty(groupId)) return (ScopeFilter.All, null);
        if (groupId == "none") return scope.IsSuperAdmin ? (new ScopeFilter(ScopeKind.Ungrouped), null) : (null, "out_of_scope");
        if (!Guid.TryParse(groupId, out var id)) return (null, "invalid_input");
        return scope.IsSuperAdmin || scope.GroupIds.Contains(id) ? (new ScopeFilter(ScopeKind.Group, id), null) : (null, "out_of_scope");
    }

    public static IQueryable<VisibleMember> VisibleMembers(AppDbContext db, AdminScope scope, ScopeFilter filter)
    {
        if (scope.IsSuperAdmin)
        {
            switch (filter.Kind)
            {
                case ScopeKind.Group:
                    return db.GroupMembers.Where(m => m.GroupId == filter.GroupId)
                        .Select(m => new VisibleMember { UserId = m.UserId, VisibleFrom = null });
                case ScopeKind.Ungrouped:
                    return db.Users.Where(u => !db.GroupMembers.Any(m => m.UserId == u.Id && db.Groups.Any(g => g.Id == m.GroupId && g.IsActive)))
                        .Select(u => new VisibleMember { UserId = u.Id, VisibleFrom = null });
                default:
                    return db.Users.Select(u => new VisibleMember { UserId = u.Id, VisibleFrom = null });
            }
        }

        var groupIds = filter.Kind == ScopeKind.Group
            ? scope.GroupIds.Where(g => g == filter.GroupId).ToList()
            : scope.GroupIds.ToList();
        if (filter.Kind == ScopeKind.Ungrouped) groupIds = [];
        return db.GroupMembers.Where(m => groupIds.Contains(m.GroupId))
            .GroupBy(m => m.UserId)
            .Select(g => new VisibleMember { UserId = g.Key, VisibleFrom = g.Min(m => m.JoinedOn) });
    }

    /// <summary>Logs of the visible members, clipped at each admin's visible start.</summary>
    public static IQueryable<DailyLog> VisibleLogs(AppDbContext db, AdminScope scope, ScopeFilter filter) =>
        from l in db.DailyLogs
        join m in VisibleMembers(db, scope, filter) on l.UserId equals m.UserId
        where m.VisibleFrom == null || l.Date >= m.VisibleFrom
        select l;

    /// <summary>The member when the admin may see him (not a member of one of his groups → null).</summary>
    public static Task<VisibleMember?> FindVisibleAsync(AppDbContext db, AdminScope scope, Guid userId, CancellationToken ct) =>
        VisibleMembers(db, scope, ScopeFilter.All).Where(m => m.UserId == userId).FirstOrDefaultAsync(ct);

    /// <summary>Active groups the admin may see.</summary>
    public static IQueryable<Group> VisibleGroups(AppDbContext db, AdminScope scope) =>
        scope.IsSuperAdmin ? db.Groups : db.Groups.Where(g => g.IsActive && scope.GroupIds.Contains(g.Id));
}

public static class AdminPolicies
{
    public const string AdminArea = "AdminArea";
    public const string SuperAdminOnly = "SuperAdminOnly";

    public static IServiceCollection AddAdminPolicies(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IGroupScope, GroupScope>();
        services.AddScoped<IAuthorizationHandler, ScopeHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(AdminArea, p => p.RequireAuthenticatedUser().AddRequirements(new ScopeRequirement(false)))
            .AddPolicy(SuperAdminOnly, p => p.RequireAuthenticatedUser().AddRequirements(new ScopeRequirement(true)));
        return services;
    }
}

public sealed class ScopeRequirement(bool superAdminOnly) : IAuthorizationRequirement
{
    public bool SuperAdminOnly { get; } = superAdminOnly;
}

public sealed class ScopeHandler(IGroupScope scope) : AuthorizationHandler<ScopeRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ScopeRequirement requirement)
    {
        var current = await scope.CurrentAsync();
        if (requirement.SuperAdminOnly ? current.IsSuperAdmin : current.IsAdmin) context.Succeed(requirement);
    }
}

/// <summary>Revokes <see cref="AppRoles.Admin"/> and rotates the security stamp immediately once zero managed groups remain.</summary>
public static class AdminRoleRevocation
{
    public static async Task RevokeIfNoGroupsAsync(AppDbContext db, UserManager<AppUser> users, Guid userId, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || await users.IsInRoleAsync(user, AppRoles.SuperAdmin)) return;
        if (await db.GroupAdmins.AnyAsync(a => a.UserId == userId, ct)) return;

        if (await users.IsInRoleAsync(user, AppRoles.Admin))
        {
            await users.RemoveFromRoleAsync(user, AppRoles.Admin);
            await users.UpdateSecurityStampAsync(user);
        }
    }
}
