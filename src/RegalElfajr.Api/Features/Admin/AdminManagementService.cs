using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Groups;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>Admin writes: password resets, groups, and who is an admin. Every action is logged (never a password).</summary>
public sealed class AdminManagementService(
    AppDbContext db, UserManager<AppUser> users, AccountService accounts, TimeProvider time, ILogger<AdminManagementService> log)
{
    private async Task<HashSet<string>> RolesOf(Guid userId, CancellationToken ct) =>
        (await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == userId select r.Name!).ToListAsync(ct)).ToHashSet();

    // ---------- password reset (A7) ----------

    public async Task<AuthResult<TemporaryPasswordResponse>> ResetPasswordAsync(AdminScope scope, Guid targetId, CancellationToken ct)
    {
        if (await ScopeQueries.FindVisibleAsync(db, scope, targetId, ct) is null) return new AuthFailure(AuthCodes.UserNotFound);
        var roles = await RolesOf(targetId, ct);
        if (roles.Contains(AppRoles.SuperAdmin)) return new AuthFailure(AuthCodes.SuperAdmin);
        // A group admin may reset plain members only: resetting an Admin would be a takeover path.
        if (!scope.IsSuperAdmin && roles.Contains(AppRoles.Admin)) return new AuthFailure(AuthCodes.OutOfScope);

        var result = await accounts.AdminResetPasswordAsync(targetId, ct);
        if (result.Ok) log.LogInformation("Audit: {Actor} reset the password of {Target}", scope.UserId, targetId);
        return result;
    }

    // ---------- groups ----------

    public async Task<AdminGroupsResponse> ListGroupsAsync(AdminScope scope, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var groups = await ScopeQueries.VisibleGroups(db, scope).OrderBy(g => g.Name).ToListAsync(ct);
        var ids = groups.Select(g => g.Id).ToList();
        var counts = (await db.GroupMembers.Where(m => ids.Contains(m.GroupId)).GroupBy(m => m.GroupId)
            .Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct)).ToDictionary(x => x.Key, x => x.N);
        var admins = scope.IsSuperAdmin
            ? (await (from a in db.GroupAdmins join u in db.Users on a.UserId equals u.Id where ids.Contains(a.GroupId)
                      select new { a.GroupId, u.Id, u.DisplayName }).ToListAsync(ct)).GroupBy(x => x.GroupId).ToDictionary(g => g.Key, g => g.ToList())
            : new();
        var creatorIds = groups.Select(g => g.CreatedById).Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
        var creators = scope.IsSuperAdmin && creatorIds.Count > 0
            ? await db.Users.Where(u => creatorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct)
            : new Dictionary<Guid, string>();

        var today = EgyptTime.Today(time);
        var end = to < today ? to : today;
        var items = new List<AdminGroupDto>();
        foreach (var g in groups)
        {
            double? rate = null;
            if (end >= from)
            {
                var logs = await ScopeQueries.VisibleLogs(db, scope, new ScopeFilter(ScopeKind.Group, g.Id))
                    .Where(l => l.Date >= from && l.Date <= end).Select(l => new { l.UserId, l.HabitKey, l.Value }).ToListAsync(ct);
                var withLog = logs.Select(l => l.UserId).Distinct().Count();
                var mosque = logs.Count(l => l.HabitKey == HabitKeys.Fajr && l.Value == 2);
                if (withLog > 0) rate = Math.Round((double)mosque / (withLog * (end.DayNumber - from.DayNumber + 1)), 4);
            }
            items.Add(new AdminGroupDto
            {
                Id = g.Id, Name = g.Name, Kind = GroupService.KindText(g.Kind), Place = g.Place, InviteCode = g.InviteCode, IsActive = g.IsActive,
                CongratsTopN = g.CongratsTopN, MemberCount = counts.GetValueOrDefault(g.Id), MosqueRate = rate,
                CreatedByName = scope.IsSuperAdmin && g.CreatedById is { } cid ? creators.GetValueOrDefault(cid) : null,
                CreatedAt = g.CreatedAt,
                Admins = admins.GetValueOrDefault(g.Id)?.Select(a => new GroupAdminRef { Id = a.Id, DisplayName = a.DisplayName }).ToList() ?? [],
            });
        }
        int? ungrouped = scope.IsSuperAdmin
            ? await ScopeQueries.VisibleMembers(db, scope, new ScopeFilter(ScopeKind.Ungrouped)).CountAsync(ct) : null;
        return new AdminGroupsResponse { Items = items, UngroupedCount = ungrouped };
    }

    public async Task<AuthResult<AdminGroupDto>> CreateGroupAsync(AdminScope scope, CreateGroupRequest request, CancellationToken ct)
    {
        var name = GroupRules.CleanName(request.Name);
        var (placeOk, place) = GroupRules.CleanPlace(request.Place);
        if (name is null || !placeOk) return new AuthFailure(AuthCodes.InvalidInput);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var group = new Group
            {
                Id = Guid.NewGuid(), Name = name, Kind = GroupRules.ParseKind(request.Kind), Place = place,
                InviteCode = InviteCodes.Generate(request.CodePrefix), CongratsTopN = request.CongratsTopN, IsActive = true,
                CreatedById = scope.UserId, CreatedAt = time.GetUtcNow(),
            };
            db.Groups.Add(group);
            try
            {
                await db.SaveChangesAsync(ct);
                log.LogInformation("Audit: {Actor} created group {Group}", scope.UserId, group.Id);
                return await ToDtoAsync(group, ct);
            }
            catch (DbUpdateException)
            {
                db.Entry(group).State = EntityState.Detached; // code collision: try another code
            }
        }
        return new AuthFailure(AuthCodes.InvalidInput);
    }

    public async Task<AuthResult<AdminGroupDto>> UpdateGroupAsync(AdminScope scope, Guid id, UpdateGroupRequest request, CancellationToken ct)
    {
        var group = await db.Groups.FirstOrDefaultAsync(g => g.Id == id, ct);
        if (group is null) return new AuthFailure(AuthCodes.GroupNotFound);
        var name = GroupRules.CleanName(request.Name);
        var (placeOk, place) = GroupRules.CleanPlace(request.Place);
        if (name is null || !placeOk) return new AuthFailure(AuthCodes.InvalidInput);
        group.Name = name;
        group.Kind = GroupRules.ParseKind(request.Kind);
        group.Place = place;
        group.IsActive = request.IsActive;
        group.CongratsTopN = request.CongratsTopN;
        await db.SaveChangesAsync(ct);
        log.LogInformation("Audit: {Actor} updated group {Group}", scope.UserId, id);
        return await ToDtoAsync(group, ct);
    }

    public async Task<AuthFailure?> DeleteGroupAsync(AdminScope scope, Guid id, CancellationToken ct)
    {
        var group = await db.Groups.FirstOrDefaultAsync(g => g.Id == id, ct);
        if (group is null) return new AuthFailure(AuthCodes.GroupNotFound);
        var adminIds = await db.GroupAdmins.Where(a => a.GroupId == id).Select(a => a.UserId).ToListAsync(ct);

        await db.MonthlyRankings.Where(r => r.GroupId == id).ExecuteDeleteAsync(ct);
        await db.Messages.Where(m => m.GroupId == id).ExecuteDeleteAsync(ct);
        await db.GroupAdmins.Where(a => a.GroupId == id).ExecuteDeleteAsync(ct);
        await db.GroupMembers.Where(m => m.GroupId == id).ExecuteDeleteAsync(ct);
        db.Groups.Remove(group);
        await db.SaveChangesAsync(ct);

        foreach (var adminId in adminIds)
            await AdminRoleRevocation.RevokeIfNoGroupsAsync(db, users, adminId, ct);

        log.LogInformation("Audit: {Actor} deleted group {Group}", scope.UserId, id);
        return null;
    }

    public async Task<AuthFailure?> RemoveGroupAdminAsync(AdminScope scope, Guid groupId, Guid userId, CancellationToken ct)
    {
        if (!await db.Groups.AnyAsync(g => g.Id == groupId, ct)) return new AuthFailure(AuthCodes.GroupNotFound);
        var removed = await db.GroupAdmins.Where(a => a.GroupId == groupId && a.UserId == userId).ExecuteDeleteAsync(ct);
        if (removed == 0) return new AuthFailure(AuthCodes.NotAdmin);
        await AdminRoleRevocation.RevokeIfNoGroupsAsync(db, users, userId, ct);
        log.LogInformation("Audit: {Actor} removed admin {Target} from group {Group}", scope.UserId, userId, groupId);
        return null;
    }

    private async Task<AdminGroupDto> ToDtoAsync(Group g, CancellationToken ct)
    {
        var creatorName = g.CreatedById is { } cid
            ? await db.Users.Where(u => u.Id == cid).Select(u => u.DisplayName).FirstOrDefaultAsync(ct)
            : null;
        return new AdminGroupDto
        {
            Id = g.Id, Name = g.Name, Kind = GroupService.KindText(g.Kind), Place = g.Place, InviteCode = g.InviteCode,
            IsActive = g.IsActive, CongratsTopN = g.CongratsTopN, CreatedByName = creatorName, CreatedAt = g.CreatedAt,
        };
    }

    public async Task<AuthResult<InviteCodeResponse>> RegenerateCodeAsync(AdminScope scope, Guid id, CancellationToken ct)
    {
        if (!scope.IsSuperAdmin && !scope.GroupIds.Contains(id)) return new AuthFailure(AuthCodes.OutOfScope);
        var group = await db.Groups.FirstOrDefaultAsync(g => g.Id == id, ct);
        if (group is null) return new AuthFailure(AuthCodes.OutOfScope);
        var prefix = group.InviteCode.Split('-')[0];
        for (var attempt = 0; attempt < 5; attempt++)
        {
            group.InviteCode = InviteCodes.Generate(prefix);
            try
            {
                await db.SaveChangesAsync(ct);
                log.LogInformation("Audit: {Actor} regenerated the code of group {Group}", scope.UserId, id);
                return new InviteCodeResponse { InviteCode = group.InviteCode };
            }
            catch (DbUpdateException) { /* collision: next code */ }
        }
        return new AuthFailure(AuthCodes.InvalidInput);
    }

    // ---------- admins (SuperAdmin only) ----------

    public async Task<AdminAccountsResponse> ListAdminsAsync(CancellationToken ct)
    {
        var rows = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id join u in db.Users on ur.UserId equals u.Id
                          where r.Name == AppRoles.Admin || r.Name == AppRoles.SuperAdmin
                          select new { u.Id, u.DisplayName, u.Email, u.LastSeenAt, Role = r.Name! }).ToListAsync(ct);
        var perUser = rows.GroupBy(r => r.Id).Select(g => g.OrderBy(r => r.Role == AppRoles.SuperAdmin ? 0 : 1).First()).ToList();
        var ids = perUser.Select(r => r.Id).ToList();
        var groups = (await (from ga in db.GroupAdmins join g in db.Groups on ga.GroupId equals g.Id where ids.Contains(ga.UserId)
                             select new { ga.UserId, g.Id, g.Name }).ToListAsync(ct)).GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.ToList());
        return new AdminAccountsResponse
        {
            Items = perUser.OrderBy(r => r.Role == AppRoles.SuperAdmin ? 0 : 1).ThenBy(r => r.DisplayName).Select(r => new AdminAccountRow
            {
                Id = r.Id, DisplayName = r.DisplayName, Email = r.Email ?? string.Empty, Role = r.Role, LastSeenAt = r.LastSeenAt,
                Groups = groups.GetValueOrDefault(r.Id)?.Select(g => new AdminGroupRef { Id = g.Id, Name = g.Name }).ToList() ?? [],
            }).ToList(),
        };
    }

    private async Task<AdminAccountRow?> RowAsync(Guid id, CancellationToken ct) =>
        (await ListAdminsAsync(ct)).Items.FirstOrDefault(r => r.Id == id);

    public async Task<AuthResult<(AddAdminResponse Response, bool Created)>> AddAdminAsync(AdminScope scope, AddAdminRequest request, CancellationToken ct)
    {
        var email = AccountService.NormalizeEmail(request.Email);
        var groupIds = request.GroupIds.Distinct().ToList();
        if (groupIds.Count > 0 && await db.Groups.CountAsync(g => groupIds.Contains(g.Id), ct) != groupIds.Count) return new AuthFailure(AuthCodes.InvalidInput);

        var user = await users.FindByEmailAsync(email);
        string? temporary = null;
        var created = false;
        if (user is null)
        {
            if (string.IsNullOrWhiteSpace(request.DisplayName)) return new AuthFailure(AuthCodes.UserNotFound);
            var made = await accounts.AdminCreateAsync(email, request.DisplayName, ct);
            if (!made.Ok) return made.Failure!;
            (user, temporary) = made.Value;
            created = true;
        }
        else if (await users.IsInRoleAsync(user, AppRoles.SuperAdmin)) return new AuthFailure(AuthCodes.SuperAdmin);

        if (!await users.IsInRoleAsync(user, AppRoles.Admin)) await users.AddToRoleAsync(user, AppRoles.Admin);
        await ReplaceGroupsAsync(user.Id, groupIds, ct);
        log.LogInformation("Audit: {Actor} made {Target} an admin of {Count} groups", scope.UserId, user.Id, groupIds.Count);
        return (new AddAdminResponse { Admin = (await RowAsync(user.Id, ct))!, TemporaryPassword = temporary }, created);
    }

    public async Task<AuthResult<AdminAccountRow>> SetGroupsAsync(AdminScope scope, Guid id, List<Guid> requested, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null) return new AuthFailure(AuthCodes.NotAdmin);
        if (await users.IsInRoleAsync(user, AppRoles.SuperAdmin)) return new AuthFailure(AuthCodes.SuperAdmin);
        if (!await users.IsInRoleAsync(user, AppRoles.Admin)) return new AuthFailure(AuthCodes.NotAdmin);
        var groupIds = requested.Distinct().ToList();
        if (groupIds.Count > 0 && await db.Groups.CountAsync(g => groupIds.Contains(g.Id), ct) != groupIds.Count) return new AuthFailure(AuthCodes.InvalidInput);
        await ReplaceGroupsAsync(id, groupIds, ct);
        if (groupIds.Count == 0) await AdminRoleRevocation.RevokeIfNoGroupsAsync(db, users, id, ct);
        log.LogInformation("Audit: {Actor} set the groups of admin {Target} to {Count} groups", scope.UserId, id, groupIds.Count);
        return (await RowAsync(id, ct))!;
    }

    public async Task<AuthFailure?> DemoteAsync(AdminScope scope, Guid id, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null) return new AuthFailure(AuthCodes.NotAdmin);
        if (await users.IsInRoleAsync(user, AppRoles.SuperAdmin)) return new AuthFailure(AuthCodes.SuperAdmin);
        await users.RemoveFromRoleAsync(user, AppRoles.Admin);
        await db.GroupAdmins.Where(a => a.UserId == id).ExecuteDeleteAsync(ct);
        await users.UpdateSecurityStampAsync(user);
        log.LogInformation("Audit: {Actor} demoted {Target}", scope.UserId, id);
        return null;
    }

    private async Task ReplaceGroupsAsync(Guid userId, List<Guid> groupIds, CancellationToken ct)
    {
        await db.GroupAdmins.Where(a => a.UserId == userId).ExecuteDeleteAsync(ct);
        db.GroupAdmins.AddRange(groupIds.Select(g => new GroupAdmin { GroupId = g, UserId = userId }));
        await db.SaveChangesAsync(ct);
    }
}
