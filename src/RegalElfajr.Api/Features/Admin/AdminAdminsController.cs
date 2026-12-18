using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>Who is an admin of what. Super admin only. No route ever grants SuperAdmin.</summary>
[ApiController]
[Authorize(Policy = AdminPolicies.SuperAdminOnly)]
[Route("api/admin/admins")]
[EnableRateLimiting(RateLimitPolicies.Admin)]
[RequestSizeLimit(8192)]
public class AdminAdminsController(AdminManagementService management, IGroupScope scopes) : ControllerBase
{
    private static IActionResult Fail(AuthFailure f) => new ObjectResult(f.ToProblem()) { StatusCode = f.Status };

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await management.ListAdminsAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Add([FromBody] AddAdminRequest request, CancellationToken ct)
    {
        var result = await management.AddAdminAsync(await scopes.CurrentAsync(ct), request, ct);
        if (!result.Ok) return Fail(result.Failure!);
        var (response, created) = result.Value;
        return created ? StatusCode(StatusCodes.Status201Created, response) : Ok(response);
    }

    [HttpPut("{id:guid}/groups")]
    public async Task<IActionResult> SetGroups(Guid id, [FromBody] AdminGroupsRequest request, CancellationToken ct)
    {
        var result = await management.SetGroupsAsync(await scopes.CurrentAsync(ct), id, request.GroupIds, ct);
        return result.Ok ? Ok(new { admin = result.Value }) : Fail(result.Failure!);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Demote(Guid id, CancellationToken ct)
    {
        var failure = await management.DemoteAsync(await scopes.CurrentAsync(ct), id, ct);
        return failure is null ? NoContent() : Fail(failure);
    }
}
