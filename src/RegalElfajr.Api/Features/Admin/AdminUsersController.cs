using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>Admin actions on users. A group admin only reaches plain members of his own groups.</summary>
[ApiController]
[Authorize(Policy = AdminPolicies.AdminArea)]
[Route("api/admin/users")]
[EnableRateLimiting(RateLimitPolicies.Admin)]
[RequestSizeLimit(8192)]
public class AdminUsersController(AdminManagementService management, IGroupScope scopes) : ControllerBase
{
    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, CancellationToken ct)
    {
        var result = await management.ResetPasswordAsync(await scopes.CurrentAsync(ct), id, ct);
        if (result.Ok) return Ok(result.Value);
        return new ObjectResult(result.Failure!.ToProblem()) { StatusCode = result.Failure.Status };
    }
}
