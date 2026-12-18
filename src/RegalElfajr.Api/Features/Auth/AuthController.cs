using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Push;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Auth;

/// <summary>Accounts: register, login, logout, me, password, recovery code, delete. Cookie auth, same origin.</summary>
[ApiController]
[Route("api/auth")]
[RequestSizeLimit(8192)]
public class AuthController(AccountService accounts, PushSubscriptionService push) : ControllerBase
{
    private Guid? UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private IActionResult Fail(AuthFailure failure)
    {
        if (failure.RetryAfter is { } wait) Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString();
        return new ObjectResult(failure.ToProblem()) { StatusCode = failure.Status };
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Register)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var result = await accounts.RegisterAsync(request, ct);
        return result.Ok ? StatusCode(StatusCodes.Status201Created, result.Value) : Fail(result.Failure!);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var result = await accounts.LoginAsync(request, ct);
        return result.Ok ? Ok(new AuthResponse { User = result.Value! }) : Fail(result.Failure!);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthGeneral)]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request, CancellationToken ct)
    {
        if (UserId is { } id && request?.PushEndpoint is { Length: > 0 } endpoint) await push.UnlinkAsync(id, endpoint, ct);
        await accounts.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.AuthGeneral)]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var account = UserId is { } id ? await accounts.CurrentAsync(id, ct) : null;
        return account is null ? Unauthorized() : Ok(new AuthResponse { User = account });
    }

    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.AuthGeneral)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        var failure = await accounts.ChangePasswordAsync(UserId!.Value, request, ct);
        return failure is null ? NoContent() : Fail(failure);
    }

    [HttpPost("recover")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Recover)]
    public async Task<IActionResult> Recover([FromBody] RecoverRequest request, CancellationToken ct)
    {
        var result = await accounts.RecoverAsync(request, HttpContext.Connection.RemoteIpAddress, ct);
        return result.Ok ? Ok(result.Value) : Fail(result.Failure!);
    }

    [HttpPost("recovery-code")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.AuthGeneral)]
    public async Task<IActionResult> NewRecoveryCode([FromBody] PasswordRequest request, CancellationToken ct)
    {
        var result = await accounts.NewRecoveryCodeAsync(UserId!.Value, request.Password, ct);
        return result.Ok ? Ok(result.Value) : Fail(result.Failure!);
    }

    [HttpPost("delete-account")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.AuthGeneral)]
    public async Task<IActionResult> DeleteAccount([FromBody] PasswordRequest request, CancellationToken ct)
    {
        var failure = await accounts.DeleteAsync(UserId!.Value, request.Password, ct);
        return failure is null ? NoContent() : Fail(failure);
    }
}
