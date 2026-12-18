using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>Groups: admins list and regenerate codes for their own; only the super admin creates and edits.</summary>
[ApiController]
[Route("api/admin/groups")]
[EnableRateLimiting(RateLimitPolicies.Admin)]
[RequestSizeLimit(8192)]
public class AdminGroupsController(AdminManagementService management, AdminQueryService queries, IGroupScope scopes) : ControllerBase
{
    private static IActionResult Fail(AuthFailure f) => new ObjectResult(f.ToProblem()) { StatusCode = f.Status };

    [HttpGet]
    [Authorize(Policy = AdminPolicies.AdminArea)]
    public async Task<IActionResult> List([FromQuery] string? from, [FromQuery] string? to, CancellationToken ct)
    {
        if (queries.ParseRange(from, to) is not { } range) return Fail(new AuthFailure(AuthCodes.InvalidInput));
        return Ok(await management.ListGroupsAsync(await scopes.CurrentAsync(ct), range.From, range.To, ct));
    }

    [HttpPost("{id:guid}/regenerate-code")]
    [Authorize(Policy = AdminPolicies.AdminArea)]
    public async Task<IActionResult> Regenerate(Guid id, CancellationToken ct)
    {
        var result = await management.RegenerateCodeAsync(await scopes.CurrentAsync(ct), id, ct);
        return result.Ok ? Ok(result.Value) : Fail(result.Failure!);
    }

    [HttpPost]
    [Authorize(Policy = AdminPolicies.SuperAdminOnly)]
    public async Task<IActionResult> Create([FromBody] CreateGroupRequest request, CancellationToken ct)
    {
        var result = await management.CreateGroupAsync(await scopes.CurrentAsync(ct), request, ct);
        return result.Ok ? StatusCode(StatusCodes.Status201Created, result.Value) : Fail(result.Failure!);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = AdminPolicies.SuperAdminOnly)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateGroupRequest request, CancellationToken ct)
    {
        var result = await management.UpdateGroupAsync(await scopes.CurrentAsync(ct), id, request, ct);
        return result.Ok ? Ok(result.Value) : Fail(result.Failure!);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AdminPolicies.SuperAdminOnly)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var failure = await management.DeleteGroupAsync(await scopes.CurrentAsync(ct), id, ct);
        return failure is null ? NoContent() : Fail(failure);
    }

    [HttpDelete("{id:guid}/admins/{userId:guid}")]
    [Authorize(Policy = AdminPolicies.SuperAdminOnly)]
    public async Task<IActionResult> RemoveAdmin(Guid id, Guid userId, CancellationToken ct)
    {
        var failure = await management.RemoveGroupAdminAsync(await scopes.CurrentAsync(ct), id, userId, ct);
        return failure is null ? NoContent() : Fail(failure);
    }
}
