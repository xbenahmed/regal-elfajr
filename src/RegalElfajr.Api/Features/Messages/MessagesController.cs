using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Messages;

/// <summary>A member's inbox.</summary>
[ApiController]
[Authorize]
[Route("api/messages")]
[EnableRateLimiting(RateLimitPolicies.AuthGeneral)]
[RequestSizeLimit(8192)]
public class MessagesController(MessageService messages) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Inbox(CancellationToken ct) => Ok(await messages.InboxAsync(UserId, ct));

    [HttpPost("read")]
    public async Task<IActionResult> Read([FromBody] ReadMessagesRequest request, CancellationToken ct)
    {
        await messages.MarkReadAsync(UserId, request.Ids, ct);
        return NoContent();
    }
}
