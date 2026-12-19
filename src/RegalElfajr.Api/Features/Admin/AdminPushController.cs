using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Push;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Admin;

public sealed record AdminPushDeviceDto(
    string ShortId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string PushHost,
    string? DeviceHint,
    bool Paused,
    int FailureCount,
    string? LastSendStatus,
    DateTimeOffset? LastSendAt,
    IReadOnlyList<NextReminderDto> NextReminders);

public sealed record AdminPushLogSummaryDto(
    string PrayerKey,
    int? Status,
    string? Error,
    int Count,
    DateTimeOffset LatestAt);

public sealed record AdminPushStatusResponse(
    bool Configured,
    bool DispatchKeyConfigured,
    int TotalSubscriptions,
    int ActiveSubscriptions,
    int PausedSubscriptions,
    int FailingSubscriptions,
    IReadOnlyList<AdminPushDeviceDto> Devices,
    IReadOnlyList<AdminPushLogSummaryDto> RecentLogs);

/// <summary>SuperAdmin-only push diagnostics: no raw endpoints, no auth secrets, no user names/emails.</summary>
[ApiController]
[Route("api/admin/push")]
[Authorize(Policy = AdminPolicies.SuperAdminOnly)]
[EnableRateLimiting(RateLimitPolicies.Admin)]
public sealed class AdminPushController(
    AppDbContext db,
    PrayerDayCache days,
    TimeProvider time,
    IOptions<PushOptions> options) : ControllerBase
{
    [HttpGet("status")]
    public async Task<ActionResult<AdminPushStatusResponse>> Status(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var o = options.Value;
        var total = await db.PushSubscriptions.CountAsync(ct);
        var paused = await db.PushSubscriptions.CountAsync(s => s.Paused, ct);
        var failing = await db.PushSubscriptions.CountAsync(s => s.FailureCount > 0, ct);

        var rows = (await db.PushSubscriptions.AsNoTracking().ToListAsync(ct))
            .OrderByDescending(s => s.UpdatedAt)
            .Take(100)
            .ToList();

        var devices = rows.Select(r => new AdminPushDeviceDto(
            PushSubscriptionService.ShortId(r.Id),
            r.CreatedAt,
            r.UpdatedAt,
            DeviceHintParser.PushHostLabel(r.Endpoint),
            r.DeviceHint,
            r.Paused,
            r.FailureCount,
            r.LastSendStatus,
            r.LastSendAt,
            r.Paused ? [] : PushSubscriptionService.NextRemindersFor(r, now, days, count: 3))).ToList();

        var since = now.AddDays(-2);
        var sinceDate = DateOnly.FromDateTime(since.UtcDateTime);
        var rawLogs = await db.PushSendLogs.AsNoTracking()
            .Where(l => l.CairoDate >= sinceDate)
            .ToListAsync(ct);
        var recentLogs = rawLogs
            .GroupBy(l => new { l.PrayerKey, l.Status, l.Error })
            .Select(g => new AdminPushLogSummaryDto(g.Key.PrayerKey, g.Key.Status, g.Key.Error, g.Count(), g.Max(x => x.SentAt)))
            .OrderByDescending(g => g.LatestAt)
            .Take(50)
            .ToList();

        return Ok(new AdminPushStatusResponse(
            o.IsConfigured,
            !string.IsNullOrWhiteSpace(o.DispatchKey),
            total,
            total - paused,
            paused,
            failing,
            devices,
            recentLogs));
    }
}
