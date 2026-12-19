using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Anonymous Web Push registration (guest exception).</summary>
[ApiController]
[AllowAnonymous]
[Route("api/push")]
[EnableRateLimiting(RateLimitPolicies.Push)]
[RequestSizeLimit(8192)]
public class PushController(
    PushSubscriptionService subscriptions,
    PushDispatcher dispatcher,
    PushTickCoordinator coordinator,
    PrayerDayCache days,
    TimeProvider time,
    IPushSender sender,
    IOptions<PushOptions> options,
    UserManager<AppUser> users) : ControllerBase
{
    private PushOptions Options => options.Value;

    [HttpGet("public-key")]
    public ActionResult<PushPublicKeyResponse> PublicKey() =>
        Options.IsConfigured ? new PushPublicKeyResponse(Options.PublicKey) : NotFound();

    [HttpPost("dispatch")]
    [EnableRateLimiting(RateLimitPolicies.PushDispatch)]
    public async Task<ActionResult<PushDispatchResponse>> Dispatch(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(Options.DispatchKey)) return NotFound();
        var supplied = Request.Headers["X-Dispatch-Key"].ToString();
        if (string.IsNullOrEmpty(supplied)) return NotFound();
        var expectedBytes = Encoding.UTF8.GetBytes(Options.DispatchKey);
        var suppliedBytes = Encoding.UTF8.GetBytes(supplied);
        if (!CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes)) return NotFound();

        var (ran, sent) = await coordinator.RunExclusiveAsync(dispatcher.TickAsync, ct);
        return Ok(new PushDispatchResponse(ran, sent));
    }

    [HttpPut("subscription")]
    public async Task<IActionResult> Put([FromBody] PushSubscriptionRequest request, CancellationToken ct)
    {
        var error = PushRequestValidation.Validate(request, Options.AllowedHosts);
        if (error is not null) return Problem(detail: $"Invalid {error}.", statusCode: StatusCodes.Status400BadRequest);

        var hint = DeviceHintParser.Parse(Request.Headers.UserAgent.ToString());
        var outcome = await subscriptions.UpsertAsync(request, (await users.GetUserAsync(User))?.Id, hint, ct);
        return outcome == UpsertOutcome.Conflict ? Problem(statusCode: StatusCodes.Status403Forbidden) : NoContent();
    }

    [HttpPost("paused")]
    public async Task<IActionResult> Paused([FromBody] PushPausedRequest request, CancellationToken ct)
    {
        if (!PushRequestValidation.IsValidPair(request.Endpoint, request.Auth, Options.AllowedHosts)) return NotFound();
        var row = await subscriptions.SetPausedAsync(request.Endpoint, request.Auth, request.Paused, ct);
        if (row is null) return NotFound();
        return Ok(BuildDiagnostic(row, "paused", StatusCodes.Status200OK));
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

    [HttpPost("habit-logged")]
    public async Task<IActionResult> HabitLogged([FromBody] HabitLoggedRequest request, CancellationToken ct)
    {
        if (PushRequestValidation.IsValidPair(request.Endpoint, request.Auth, Options.AllowedHosts)
            && DateOnly.TryParseExact(request.Date, "yyyy-MM-dd", out var date))
            await subscriptions.SetHabitLoggedAsync(request.Endpoint, request.Auth, date, request.Habit, request.Logged, ct);
        return NoContent();
    }

    [HttpPost("diagnostics")]
    public async Task<ActionResult<PushDiagnosticResponse>> Diagnostics([FromBody] PushEndpointRequest request, CancellationToken ct)
    {
        if (!PushRequestValidation.IsValidPair(request.Endpoint, request.Auth, Options.AllowedHosts)) return NotFound();
        var row = await subscriptions.FindAuthedAsync(request.Endpoint, request.Auth, ct);
        return row is null ? NotFound() : Ok(BuildDiagnostic(row, "status", StatusCodes.Status200OK));
    }

    [HttpPost("test")]
    [EnableRateLimiting(RateLimitPolicies.PushTest)]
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
        var message = new PushMessage(PushPayload.Build(copy, "test", "/account"), TimeSpan.FromSeconds(300), "test");
        PushSendResult result;
        try
        {
            result = await sender.SendAsync(new PushTarget(row.Endpoint, row.P256dh, row.Auth), message, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            await subscriptions.RecordDirectResultAsync(row.Id, null, "failed", ct);
            return StatusCode(StatusCodes.Status502BadGateway, BuildDiagnostic(row, "direct", StatusCodes.Status502BadGateway));
        }

        switch (result.Status)
        {
            case PushSendStatus.Sent:
                await subscriptions.RecordDirectResultAsync(row.Id, result.HttpStatus, "sent", ct);
                return Accepted(BuildDiagnostic(row, "direct", result.HttpStatus ?? StatusCodes.Status201Created));
            case PushSendStatus.Gone:
                var shortId = PushSubscriptionService.ShortId(row.Id);
                await subscriptions.UnsubscribeAsync(request.Endpoint, request.Auth, ct);
                return StatusCode(StatusCodes.Status410Gone, new PushDiagnosticResponse("direct", result.HttpStatus ?? StatusCodes.Status410Gone, shortId));
            default:
                await subscriptions.RecordDirectResultAsync(row.Id, result.HttpStatus, "failed", ct);
                return StatusCode(StatusCodes.Status502BadGateway, BuildDiagnostic(row, "direct", result.HttpStatus ?? StatusCodes.Status502BadGateway));
        }
    }

    [HttpPost("test-scheduled")]
    [EnableRateLimiting(RateLimitPolicies.PushTest)]
    public async Task<IActionResult> TestScheduled([FromBody] PushEndpointRequest request, CancellationToken ct)
    {
        if (!Options.IsConfigured) return Problem(statusCode: StatusCodes.Status503ServiceUnavailable);
        if (!PushRequestValidation.IsValidPair(request.Endpoint, request.Auth, Options.AllowedHosts)) return NotFound();

        if (!subscriptions.TryTakeScheduledTestQuota(request.Endpoint))
        {
            Response.Headers.RetryAfter = "3600";
            return Problem(statusCode: StatusCodes.Status429TooManyRequests);
        }

        var (row, scheduledFor) = await subscriptions.ScheduleTestAsync(request.Endpoint, request.Auth, ct);
        if (row is null || scheduledFor is null) return NotFound();
        return Accepted(BuildDiagnostic(row, "scheduled", StatusCodes.Status202Accepted, scheduledFor));
    }

    private PushDiagnosticResponse BuildDiagnostic(PushSubscription row, string path, int status, DateTimeOffset? scheduledFor = null)
    {
        var next = PushSubscriptionService.NextRemindersFor(row, time.GetUtcNow(), days, count: 1).FirstOrDefault();
        return new PushDiagnosticResponse(
            path,
            status,
            PushSubscriptionService.ShortId(row.Id),
            row.Paused,
            scheduledFor,
            next?.At,
            next?.Label,
            row.LastSendStatus,
            row.LastSendAt);
    }
}
