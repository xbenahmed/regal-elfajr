using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Logs;

/// <summary>The one sync endpoint: push the device's changes, pull the server's since the cursor.</summary>
[ApiController]
[Authorize]
[Route("api/sync")]
[EnableRateLimiting(RateLimitPolicies.Sync)]
[RequestSizeLimit(262144)]
public class SyncController(LogSyncService sync) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Post([FromBody] SyncRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();

        var result = await sync.SyncAsync(userId, request, ct);
        switch (result.Status)
        {
            case SyncStatus.NoUser:
                return Unauthorized();
            case SyncStatus.Conflict:
                Response.Headers.RetryAfter = "2";
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "Another device is syncing. Try again.");
            default:
                return Ok(result.Response);
        }
    }
}
