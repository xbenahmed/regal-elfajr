using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Tests.Support;

/// <summary>
/// Test-only endpoints standing in for controllers that don't exist yet (M2). Lives in the test assembly and is
/// added to the app only when <c>ApiFactory(probes: true)</c>. Never move this into the API project.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/_probe")]
public class ProbeController : ControllerBase
{
    [HttpPost("login"), EnableRateLimiting("login")] public IActionResult Login() => NoContent();
    [HttpPost("register"), EnableRateLimiting("register")] public IActionResult Register() => NoContent();
    [HttpPost("recover"), EnableRateLimiting("recover")] public IActionResult Recover() => NoContent();
    [HttpPost("auth-general"), EnableRateLimiting("auth-general")] public IActionResult AuthGeneral() => NoContent();
    [HttpPost("sync"), EnableRateLimiting("sync")] public IActionResult Sync() => NoContent();

    [HttpPost("echo")] public IActionResult Echo() => Ok(new { ok = true });
    [HttpPut("echo")] public IActionResult EchoPut() => NoContent();
    [HttpPatch("echo")] public IActionResult EchoPatch() => NoContent();
    [HttpDelete("echo")] public IActionResult EchoDelete() => NoContent();
    [HttpGet("echo")] public IActionResult EchoGet() => Ok(new { ok = true });

    [HttpGet("throw")] public IActionResult Throw() => throw new InvalidOperationException("PROBE-SECRET-DETAIL");

    [HttpGet("ip")] public IActionResult Ip() => Ok(new { ip = HttpContext.Connection.RemoteIpAddress?.ToString() });

    [HttpGet("hold")]
    public async Task<IActionResult> Hold([FromServices] HoldGate gate, CancellationToken ct)
    {
        gate.Entered.TrySetResult();
        await gate.Release.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
        return Ok(new { released = true });
    }

    [HttpPost("sign-in")]
    public async Task<IActionResult> SignIn([FromServices] UserManager<AppUser> users, [FromServices] SignInManager<AppUser> signIn,
        [FromQuery] string? email = null)
    {
        var address = email ?? $"probe-{Guid.NewGuid():N}@example.com";
        var user = new AppUser { UserName = address, Email = address, DisplayName = "Probe", CreatedAt = DateTimeOffset.UtcNow, LastSeenAt = DateTimeOffset.UtcNow };
        var created = await users.CreateAsync(user, "probe-password-1");
        if (!created.Succeeded) return BadRequest(created.Errors);
        await signIn.SignInAsync(user, isPersistent: true);
        return Ok(new { id = user.Id });
    }

}

/// <summary>The one probe that needs a signed-in user.</summary>
[ApiController]
[Authorize]
[Route("api/_probe/secret")]
public class ProbeSecretController : ControllerBase
{
    [HttpGet] public IActionResult Secret() => Ok(new { secret = true });
}

/// <summary>Deterministic barrier for concurrency-limit tests.</summary>
public sealed class HoldGate
{
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}
