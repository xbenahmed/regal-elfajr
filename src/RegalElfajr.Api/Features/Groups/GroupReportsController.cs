using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Messages;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Groups;

/// <summary>User-submitted group name reports (max 5/user/day + deduped per group while unresolved).</summary>
[ApiController]
[Authorize]
[EnableRateLimiting(RateLimitPolicies.Groups)]
[RequestSizeLimit(4096)]
public class GroupReportsController(AppDbContext db, TimeProvider time) : ControllerBase
{
    public const int MaxReportsPerUserPerDay = 5;
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static IActionResult Fail(AuthFailure f) => new ObjectResult(f.ToProblem()) { StatusCode = f.Status };

    [HttpPost("api/groups/report")]
    public async Task<IActionResult> ReportByCode([FromBody] ReportGroupByCodeRequest request, CancellationToken ct)
    {
        var code = InviteCodes.Normalize(request.Code);
        if (code is null) return Fail(new AuthFailure(AuthCodes.InvalidCode));
        var groupId = await db.Groups.AsNoTracking()
            .Where(g => g.InviteCode == code && g.IsActive)
            .Select(g => (Guid?)g.Id)
            .FirstOrDefaultAsync(ct);
        if (groupId is not { } gid) return Fail(new AuthFailure(AuthCodes.InvalidCode));
        return await SubmitAsync(gid, request.Reason, request.Note, ct);
    }

    [HttpPost("api/groups/{id:guid}/report")]
    public async Task<IActionResult> ReportById(Guid id, [FromBody] ReportGroupRequest request, CancellationToken ct)
    {
        var exists = await db.Groups.AsNoTracking().AnyAsync(g => g.Id == id && g.IsActive, ct);
        if (!exists) return Fail(new AuthFailure(AuthCodes.GroupNotFound));
        return await SubmitAsync(id, request.Reason, request.Note, ct);
    }

    private async Task<IActionResult> SubmitAsync(Guid groupId, string reason, string? rawNote, CancellationToken ct)
    {
        var note = string.IsNullOrWhiteSpace(rawNote) ? null : rawNote.Trim();
        if (note is not null && note.Any(char.IsControl)) return Fail(new AuthFailure(AuthCodes.InvalidInput));

        var userId = UserId;
        var alreadyOpen = await db.GroupReports.AnyAsync(
            r => r.GroupId == groupId && r.ReporterUserId == userId && r.ResolvedAt == null, ct);
        if (alreadyOpen) return Ok(new { reported = true, duplicate = true });

        var today = EgyptTime.Today(time);
        var todayCount = await db.GroupReports.CountAsync(r => r.ReporterUserId == userId && r.CairoDate == today, ct);
        if (todayCount >= MaxReportsPerUserPerDay) return Fail(new AuthFailure(AuthCodes.ReportDailyLimit));

        db.GroupReports.Add(new GroupReport
        {
            GroupId = groupId,
            ReporterUserId = userId,
            Reason = reason,
            Note = note,
            CairoDate = today,
            CreatedAt = time.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, new { reported = true, duplicate = false });
    }
}

/// <summary>SuperAdmin review queue for reported groups, with one-click disable.</summary>
[ApiController]
[Authorize(Policy = AdminPolicies.SuperAdminOnly)]
[Route("api/admin/group-reports")]
[EnableRateLimiting(RateLimitPolicies.Admin)]
[RequestSizeLimit(4096)]
public class AdminGroupReportsController(AppDbContext db, IGroupScope scopes, TimeProvider time) : ControllerBase
{
    private static IActionResult Fail(AuthFailure f) => new ObjectResult(f.ToProblem()) { StatusCode = f.Status };

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeResolved = false, CancellationToken ct = default)
    {
        var query = db.GroupReports.AsNoTracking();
        if (!includeResolved) query = query.Where(r => r.ResolvedAt == null);
        var rows = await query.OrderByDescending(r => r.Id).Take(200).ToListAsync(ct);
        var gids = rows.Select(r => r.GroupId).Distinct().ToList();
        var uids = rows.Select(r => r.ReporterUserId).Distinct().ToList();
        var groups = await db.Groups.AsNoTracking().Where(g => gids.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, g => new { g.Name, g.IsActive }, ct);
        var reporters = await db.Users.AsNoTracking().Where(u => uids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        return Ok(rows.Select(r => new GroupReportDto
        {
            Id = r.Id,
            GroupId = r.GroupId,
            GroupName = groups.GetValueOrDefault(r.GroupId)?.Name ?? string.Empty,
            GroupIsActive = groups.GetValueOrDefault(r.GroupId)?.IsActive ?? false,
            ReporterName = reporters.GetValueOrDefault(r.ReporterUserId) ?? string.Empty,
            Reason = r.Reason,
            Note = r.Note,
            CreatedAt = r.CreatedAt,
            ResolvedAt = r.ResolvedAt,
        }).ToList());
    }

    [HttpPost("{id:long}/disable-group")]
    public async Task<IActionResult> DisableGroup(long id, CancellationToken ct)
    {
        var report = await db.GroupReports.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (report is null) return Fail(new AuthFailure(AuthCodes.ReportNotFound));

        var scope = await scopes.CurrentAsync(ct);
        var now = time.GetUtcNow();
        var group = await db.Groups.FirstOrDefaultAsync(g => g.Id == report.GroupId, ct);
        if (group is not null) group.IsActive = false;

        var open = await db.GroupReports.Where(r => r.GroupId == report.GroupId && r.ResolvedAt == null).ToListAsync(ct);
        foreach (var r in open)
        {
            r.ResolvedAt = now;
            r.ResolvedById = scope.UserId;
        }
        await db.SaveChangesAsync(ct);
        return Ok(new { disabled = true, resolved = open.Count });
    }

    [HttpPost("{id:long}/dismiss")]
    public async Task<IActionResult> Dismiss(long id, CancellationToken ct)
    {
        var report = await db.GroupReports.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (report is null) return Fail(new AuthFailure(AuthCodes.ReportNotFound));
        var scope = await scopes.CurrentAsync(ct);
        report.ResolvedAt = time.GetUtcNow();
        report.ResolvedById = scope.UserId;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
