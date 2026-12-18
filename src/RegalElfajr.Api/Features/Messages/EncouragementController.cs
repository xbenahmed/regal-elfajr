using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Messages;

/// <summary>Member encouragement template list and anonymous member-to-member phrase sending.</summary>
[ApiController]
[Authorize]
[RequestSizeLimit(4096)]
public class EncouragementController(EncouragementService service) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static IActionResult Fail(AuthFailure f) => new ObjectResult(f.ToProblem()) { StatusCode = f.Status };

    [HttpGet("api/encouragement/templates")]
    [EnableRateLimiting(RateLimitPolicies.Groups)]
    public async Task<IActionResult> Templates(CancellationToken ct) => Ok(await service.ListActiveAsync(ct));

    [HttpPost("api/groups/{id:guid}/encourage")]
    [EnableRateLimiting(RateLimitPolicies.Groups)]
    public async Task<IActionResult> Encourage(Guid id, [FromBody] SendEncouragementRequest request, CancellationToken ct)
    {
        var failure = await service.SendToMemberAsync(UserId, id, request, ct);
        return failure is null ? Ok(new { sent = true }) : Fail(failure);
    }
}

/// <summary>Group admin action to encourage inactive members with a fixed template (once/day/group, returns count only).</summary>
[ApiController]
[Authorize(Policy = AdminPolicies.AdminArea)]
[Route("api/admin/groups/{id:guid}/encourage-inactive")]
[EnableRateLimiting(RateLimitPolicies.AdminMessages)]
[RequestSizeLimit(4096)]
public class AdminEncourageInactiveController(EncouragementService service, IGroupScope scopes) : ControllerBase
{
    private static IActionResult Fail(AuthFailure f) => new ObjectResult(f.ToProblem()) { StatusCode = f.Status };

    [HttpPost]
    public async Task<IActionResult> EncourageInactive(Guid id, [FromBody] EncourageInactiveRequest request, CancellationToken ct)
    {
        var result = await service.EncourageInactiveAsync(await scopes.CurrentAsync(ct), id, request, ct);
        return result.Ok ? Ok(result.Value) : Fail(result.Failure!);
    }
}

/// <summary>SuperAdmin management of encouragement phrase templates.</summary>
[ApiController]
[Authorize(Policy = AdminPolicies.SuperAdminOnly)]
[Route("api/admin/templates")]
[EnableRateLimiting(RateLimitPolicies.Admin)]
[RequestSizeLimit(8192)]
public class AdminTemplatesController(EncouragementService service) : ControllerBase
{
    private static IActionResult Fail(AuthFailure f) => new ObjectResult(f.ToProblem()) { StatusCode = f.Status };

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await service.ListAllAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UpsertTemplateRequest request, CancellationToken ct)
    {
        var result = await service.CreateTemplateAsync(request, ct);
        return result.Ok ? StatusCode(StatusCodes.Status201Created, result.Value) : Fail(result.Failure!);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpsertTemplateRequest request, CancellationToken ct)
    {
        var result = await service.UpdateTemplateAsync(id, request, ct);
        return result.Ok ? Ok(result.Value) : Fail(result.Failure!);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Disable(int id, CancellationToken ct)
    {
        var failure = await service.DisableTemplateAsync(id, ct);
        return failure is null ? NoContent() : Fail(failure);
    }
}
