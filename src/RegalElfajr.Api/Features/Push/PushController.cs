using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Anonymous Web Push registration (guest exception).</summary>
[ApiController]
[AllowAnonymous]
[Route("api/push")]
[EnableRateLimiting("push")]
[RequestSizeLimit(8192)]
public class PushController(
    PushSubscriptionService subscriptions,
    IPushSender sender,
    IOptions<PushOptions> options,
    UserManager<AppUser> users) : ControllerBase
{
    private PushOptions Options => options.Value;

    [HttpGet("public-key")]
    public ActionResult<PushPublicKeyResponse> PublicKey() =>
        Options.IsConfigured ? new PushPublicKeyResponse(Options.PublicKey) : NotFound();

    [HttpPut("subscription")]
    public async Task<IActionResult> Put([FromBody] PushSubscriptionRequest request, CancellationToken ct)
    {
        var error = PushRequestValidation.Validate(request, Options.AllowedHosts);
        if (error is not null) return Problem(detail: $"Invalid {error}.", statusCode: StatusCodes.Status400BadRequest);

        var outcome = await subscriptions.UpsertAsync(request, (await users.GetUserAsync(User))?.Id, ct);
        return outcome == UpsertOutcome.Conflict ? Problem(statusCode: StatusCodes.Status403Forbidden) : NoContent();
    }

    [HttpPost("unsubscribe")]
    public async Task<IActionResult> Unsubscribe([FromBody] PushEndpointRequest request, CancellationToken ct)
    {
        if (PushRequestValidation.IsValidPair(request.Endpoint, request.Auth, Options.AllowedHosts))
            await subscriptions.UnsubscribeAsync(request.Endpoint, request.Auth, ct);
        return NoContent();
    }

    [HttpPost("fajr-logged")]
    public async Task<IActionResult> FajrLogged([FromBody] FajrLoggedRequest request, CancellationToken ct)
    {
        if (PushRequestValidation.IsValidPair(request.Endpoint, request.Auth, Options.AllowedHosts)
            && DateOnly.TryParseExact(request.Date, "yyyy-MM-dd", out var date))
            await subscriptions.SetFajrLoggedAsync(request.Endpoint, request.Auth, date, request.Logged, ct);
        return NoContent();
    }

    [HttpPost("test")]
    [EnableRateLimiting("push-test")]
    public async Task<IActionResult> Test([FromBody] PushEndpointRequest request, CancellationToken ct)
    {
        if (!Options.IsConfigured) return Problem(statusCode: StatusCodes.Status503ServiceUnavailable);
        if (!PushRequestValidation.IsValidPair(request.Endpoint, request.Auth, Options.AllowedHosts)) return NotFound();

        var row = await subscriptions.FindAuthedAsync(request.Endpoint, request.Auth, ct);
        if (row is null) return NotFound();
        if (!subscriptions.TryTakeTestQuota(request.Endpoint))
        {
            Response.Headers.RetryAfter = "600";
            return Problem(statusCode: StatusCodes.Status429TooManyRequests);
        }

        var copy = ReminderCopy.Test();
        var message = new PushMessage(PushPayload.Build(copy, "test"), TimeSpan.FromSeconds(300), "test");
        PushSendResult result;
        try
        {
            result = await sender.SendAsync(new PushTarget(row.Endpoint, row.P256dh, row.Auth), message, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return Problem(statusCode: StatusCodes.Status502BadGateway);
        }

        switch (result.Status)
        {
            case PushSendStatus.Sent:
                return Accepted();
            case PushSendStatus.Gone:
                await subscriptions.UnsubscribeAsync(request.Endpoint, request.Auth, ct);
                return Problem(statusCode: StatusCodes.Status410Gone);
            default:
                return Problem(statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
