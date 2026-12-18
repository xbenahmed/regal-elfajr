using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Groups;

/// <summary>Groups for members: see mine, preview a code, join, leave. Aggregates only.</summary>
[ApiController]
[Authorize]
[Route("api/groups")]
[RequestSizeLimit(8192)]
public class GroupsController(GroupService groups) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private IActionResult Fail(AuthFailure failure) => new ObjectResult(failure.ToProblem()) { StatusCode = failure.Status };

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.GroupsCreate)]
    public async Task<IActionResult> Create([FromBody] CreateSelfGroupRequest request, CancellationToken ct)
    {
        var result = await groups.CreateAsync(UserId, request, ct);
        return result.Ok ? StatusCode(StatusCodes.Status201Created, result.Value) : Fail(result.Failure!);
    }

    [HttpGet("mine")]
    [EnableRateLimiting(RateLimitPolicies.AuthGeneral)]
    public async Task<IActionResult> Mine(CancellationToken ct) =>
        Ok(new MyGroupsResponse { Items = await groups.MineAsync(UserId, ct) });

    [HttpGet("preview")]
    [EnableRateLimiting(RateLimitPolicies.Groups)]
    public async Task<IActionResult> Preview([FromQuery] string? code, CancellationToken ct)
    {
        var preview = await groups.PreviewAsync(UserId, code, ct);
        return preview is null ? Fail(new AuthFailure(AuthCodes.InvalidCode)) : Ok(preview);
    }

    [HttpPost("join")]
    [EnableRateLimiting(RateLimitPolicies.Groups)]
    public async Task<IActionResult> Join([FromBody] JoinGroupRequest request, CancellationToken ct)
    {
        var result = await groups.JoinAsync(UserId, request.Code, ct);
        return result.Ok ? Ok(result.Value) : Fail(result.Failure!);
    }

    [HttpDelete("{id:guid}/membership")]
    [EnableRateLimiting(RateLimitPolicies.AuthGeneral)]
    public async Task<IActionResult> Leave(Guid id, CancellationToken ct)
    {
        await groups.LeaveAsync(UserId, id, ct);
        return NoContent();
    }
}
