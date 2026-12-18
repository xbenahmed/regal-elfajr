using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Rankings;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>App-wide settings editable only by the super admin.</summary>
[ApiController]
[Authorize(Policy = AdminPolicies.SuperAdminOnly)]
[Route("api/admin/settings")]
[EnableRateLimiting(RateLimitPolicies.Admin)]
[RequestSizeLimit(8192)]
public class AdminSettingsController(
    AppSettingsService settings,
    IGroupScope scopes,
    TimeProvider time,
    ILogger<AdminSettingsController> logger) : ControllerBase
{
    [HttpPut("hijri-offset")]
    public async Task<IActionResult> PutHijriOffset([FromBody] HijriOffsetRequest request, CancellationToken ct)
    {
        var scope = await scopes.CurrentAsync(ct);
        await settings.SetHijriOffsetAsync(request.Offset, ct);
        var today = HijriCalendar.ToHijri(EgyptTime.Today(time), request.Offset);
        logger.LogInformation("Audit: {Actor} set HijriOffset to {Offset}", scope.UserId, request.Offset);
        return Ok(new HijriOffsetResponse
        {
            HijriOffset = request.Offset,
            Today = new HijriTodayDto { Year = today.Year, Month = today.Month, Day = today.Day },
        });
    }
}
