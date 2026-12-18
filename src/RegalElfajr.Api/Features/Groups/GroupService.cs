using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Auth;

namespace RegalElfajr.Api.Features.Groups;

/// <summary>
/// What a MEMBER may do with groups. A member gets aggregates only: counts, the admins' names, and how many prayed Fajr
/// in the mosque today. Never a member list or a per-member field (PRD §12.4: no public list of who missed).
/// </summary>
public sealed class GroupService(AppDbContext db, UserManager<AppUser> users, RoleManager<IdentityRole<Guid>> roles, TimeProvider time)
{
    public const int MaxGroupsPerUser = 10;
    public const int MaxCreatedGroupsPerUser = 3;
    public const int DefaultCongratsTopN = 10;

    public static string KindText(GroupKind kind) => kind.ToString().ToLowerInvariant();

    public async Task<AuthResult<MyGroupDto>> CreateAsync(Guid userId, CreateSelfGroupRequest request, CancellationToken ct)
    {
        var name = GroupRules.CleanName(request.Name);
        var (placeOk, place) = GroupRules.CleanPlace(request.Place);
        if (name is null || !placeOk) return new AuthFailure(AuthCodes.InvalidInput);

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return new AuthFailure(AuthCodes.InvalidCredentials);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var createdCount = await db.Groups.CountAsync(g => g.CreatedById == userId, ct);
        if (createdCount >= MaxCreatedGroupsPerUser) return new AuthFailure(AuthCodes.GroupCreateLimit);

        var memberCount = await (from m in db.GroupMembers join g in db.Groups on m.GroupId equals g.Id
                                 where m.UserId == userId && g.IsActive select m).CountAsync(ct);
        if (memberCount >= MaxGroupsPerUser) return new AuthFailure(AuthCodes.TooManyGroups);

        var now = time.GetUtcNow();
        var today = EgyptTime.Today(time);
        string? inviteCode = null;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = InviteCodes.Generate();
            if (!await db.Groups.AnyAsync(g => g.InviteCode == candidate, ct))
            {
                inviteCode = candidate;
                break;
            }
        }
        if (inviteCode is null) return new AuthFailure(AuthCodes.InvalidInput);

        var group = new Group
        {
            Id = Guid.NewGuid(),
            Name = name,
            Kind = GroupRules.ParseKind(request.Kind),
            Place = place,
            InviteCode = inviteCode,
            CongratsTopN = DefaultCongratsTopN,
            IsActive = true,
            CreatedById = userId,
            CreatedAt = now,
        };
        var member = new GroupMember { GroupId = group.Id, UserId = userId, JoinedAt = now, JoinedOn = today };
        db.Groups.Add(group);
        db.GroupMembers.Add(member);
        db.GroupAdmins.Add(new GroupAdmin { GroupId = group.Id, UserId = userId });
        await db.SaveChangesAsync(ct);

        if (await db.Groups.CountAsync(g => g.CreatedById == userId, ct) > MaxCreatedGroupsPerUser)
        {
            await tx.RollbackAsync(ct);
            return new AuthFailure(AuthCodes.GroupCreateLimit);
        }

        if (!await roles.RoleExistsAsync(AppRoles.Admin))
            await roles.CreateAsync(new IdentityRole<Guid>(AppRoles.Admin));
        if (!await users.IsInRoleAsync(user, AppRoles.Admin))
            await users.AddToRoleAsync(user, AppRoles.Admin);

        await tx.CommitAsync(ct);
        return await ToDtoAsync(group, member, userId, ct);
    }

    public async Task<GroupPreviewDto?> PreviewAsync(Guid userId, string? rawCode, CancellationToken ct)
    {
        var group = await FindActiveAsync(rawCode, ct);
        if (group is null) return null;
        return new GroupPreviewDto
        {
            Name = group.Name,
            Kind = KindText(group.Kind),
            Place = group.Place,
            MemberCount = await db.GroupMembers.CountAsync(m => m.GroupId == group.Id, ct),
            Admins = await AdminNamesAsync(group.Id, ct),
            AlreadyMember = await db.GroupMembers.AnyAsync(m => m.GroupId == group.Id && m.UserId == userId, ct),
        };
    }

    public async Task<AuthResult<MyGroupDto>> JoinAsync(Guid userId, string? rawCode, CancellationToken ct)
    {
        var group = await FindActiveAsync(rawCode, ct);
        if (group is null) return new AuthFailure(AuthCodes.InvalidCode);

        var existing = await db.GroupMembers.FirstOrDefaultAsync(m => m.GroupId == group.Id && m.UserId == userId, ct);
        if (existing is null)
        {
            var count = await (from m in db.GroupMembers join g in db.Groups on m.GroupId equals g.Id
                               where m.UserId == userId && g.IsActive select m).CountAsync(ct);
            if (count >= MaxGroupsPerUser) return new AuthFailure(AuthCodes.TooManyGroups);
            existing = new GroupMember
            {
                GroupId = group.Id,
                UserId = userId,
                JoinedAt = time.GetUtcNow(),
                JoinedOn = EgyptTime.Today(time),
            };
            db.GroupMembers.Add(existing);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Two joins raced into the primary key: the other one won, which is fine.
                db.Entry(existing).State = EntityState.Detached;
                existing = await db.GroupMembers.AsNoTracking().FirstAsync(m => m.GroupId == group.Id && m.UserId == userId, ct);
            }
        }
        return await ToDtoAsync(group, existing, userId, ct);
    }

    public async Task<List<MyGroupDto>> MineAsync(Guid userId, CancellationToken ct)
    {
        var rows = await (from m in db.GroupMembers
                          join g in db.Groups on m.GroupId equals g.Id
                          where m.UserId == userId && g.IsActive
                          select new { Group = g, Member = m }).ToListAsync(ct);
        var result = new List<MyGroupDto>();
        foreach (var row in rows.OrderBy(r => r.Member.JoinedAt))
            result.Add(await ToDtoAsync(row.Group, row.Member, userId, ct));
        return result;
    }

    public async Task LeaveAsync(Guid userId, Guid groupId, CancellationToken ct)
    {
        await db.GroupMembers.Where(m => m.GroupId == groupId && m.UserId == userId).ExecuteDeleteAsync(ct);
        var removedAdmin = await db.GroupAdmins.Where(a => a.GroupId == groupId && a.UserId == userId).ExecuteDeleteAsync(ct);
        if (removedAdmin > 0) await AdminRoleRevocation.RevokeIfNoGroupsAsync(db, users, userId, ct);
    }

    private async Task<Group?> FindActiveAsync(string? rawCode, CancellationToken ct)
    {
        var code = InviteCodes.Normalize(rawCode);
        return code is null ? null : await db.Groups.FirstOrDefaultAsync(g => g.InviteCode == code && g.IsActive, ct);
    }

    private Task<List<string>> AdminNamesAsync(Guid groupId, CancellationToken ct) =>
        (from a in db.GroupAdmins join u in db.Users on a.UserId equals u.Id
         where a.GroupId == groupId orderby u.DisplayName select u.DisplayName).ToListAsync(ct);

    private async Task<MyGroupDto> ToDtoAsync(Group grp, GroupMember member, Guid userId, CancellationToken ct)
    {
        var today = EgyptTime.Today(time);
        var fajr = await (from l in db.DailyLogs
                          join m in db.GroupMembers on l.UserId equals m.UserId
                          where m.GroupId == grp.Id && l.Date == today && l.HabitKey == HabitKeys.Fajr && l.Value == 2
                          select l.Id).CountAsync(ct);
        return new MyGroupDto
        {
            Id = grp.Id,
            Name = grp.Name,
            Kind = KindText(grp.Kind),
            Place = grp.Place,
            InviteCode = grp.InviteCode,
            MemberCount = await db.GroupMembers.CountAsync(m => m.GroupId == grp.Id, ct),
            Admins = await AdminNamesAsync(grp.Id, ct),
            FajrMosqueToday = fajr,
            JoinedAt = member.JoinedAt,
            IsAdmin = await db.GroupAdmins.AnyAsync(a => a.GroupId == grp.Id && a.UserId == userId, ct),
        };
    }
}
