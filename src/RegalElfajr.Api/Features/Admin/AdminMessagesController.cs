using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Messages;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>Admin messages: send (scoped, all-or-nothing) and the sent list.</summary>
[ApiController]
[Authorize(Policy = AdminPolicies.AdminArea)]
[Route("api/admin/messages")]
[RequestSizeLimit(32768)]
public class AdminMessagesController(MessageService messages, IGroupScope scopes) : ControllerBase
{
    private static IActionResult Fail(AuthFailure f) => new ObjectResult(f.ToProblem()) { StatusCode = f.Status };

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.AdminMessages)]
    public async Task<IActionResult> Send([FromBody] SendMessageRequest request, CancellationToken ct)
    {
        var result = await messages.SendAsync(await scopes.CurrentAsync(ct), request, ct);
        return result.Ok ? StatusCode(StatusCodes.Status201Created, result.Value) : Fail(result.Failure!);
    }

    [HttpGet]
    [EnableRateLimiting(RateLimitPolicies.Admin)]
    public async Task<IActionResult> Sent([FromQuery] string? groupId, [FromQuery] int page = 1, CancellationToken ct = default)
    {
        var scope = await scopes.CurrentAsync(ct);
        var (filter, error) = ScopeQueries.Resolve(scope, groupId);
        if (error is not null || page < 1) return Fail(new AuthFailure(error == "out_of_scope" ? AuthCodes.OutOfScope : AuthCodes.InvalidInput));
        return Ok(await messages.SentAsync(scope, filter!.Value.GroupId, page, ct));
    }
}
