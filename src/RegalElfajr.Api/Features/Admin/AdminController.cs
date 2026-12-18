using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>Admin dashboard reads. Policy AdminArea reads the database on every request; every query is scoped.</summary>
[ApiController]
[Authorize(Policy = AdminPolicies.AdminArea)]
[Route("api/admin")]
[EnableRateLimiting(RateLimitPolicies.Admin)]
[RequestSizeLimit(8192)]
public class AdminController(AdminQueryService queries, IGroupScope scopes) : ControllerBase
{
    private static IActionResult Fail(string code)
    {
        var failure = new AuthFailure(code);
        return new ObjectResult(failure.ToProblem()) { StatusCode = failure.Status };
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct) => Ok(await queries.MeAsync(await scopes.CurrentAsync(ct), ct));

    [HttpGet("overview")]
    public async Task<IActionResult> Overview([FromQuery] string? groupId, [FromQuery] string? from, [FromQuery] string? to, CancellationToken ct)
    {
        var scope = await scopes.CurrentAsync(ct);
        var (filter, error) = ScopeQueries.Resolve(scope, groupId);
        if (error is not null) return Fail(error == "out_of_scope" ? AuthCodes.OutOfScope : AuthCodes.InvalidInput);
        if (queries.ParseRange(from, to) is not { } range) return Fail(AuthCodes.InvalidInput);
        return Ok(await queries.OverviewAsync(scope, filter!.Value, range.From, range.To, ct));
    }

    [HttpGet("users")]
    [Authorize(Policy = AdminPolicies.SuperAdminOnly)]
    public async Task<IActionResult> Users([FromQuery] string? groupId, [FromQuery] string? q, [FromQuery] string? status,
        [FromQuery] string? from, [FromQuery] string? to, [FromQuery] int page = 1, CancellationToken ct = default)
    {
        var scope = await scopes.CurrentAsync(ct);
        var (filter, error) = ScopeQueries.Resolve(scope, groupId);
        if (error is not null) return Fail(error == "out_of_scope" ? AuthCodes.OutOfScope : AuthCodes.InvalidInput);
        if (queries.ParseRange(from, to) is not { } range || page < 1 || (q?.Length ?? 0) > 64
            || status is not (null or "all" or "active" or "stopped")) return Fail(AuthCodes.InvalidInput);
        return Ok(await queries.UsersAsync(scope, filter!.Value, q, status ?? "all", range.From, range.To, page, ct));
    }

    [HttpGet("users/{id:guid}/report")]
    [Authorize(Policy = AdminPolicies.SuperAdminOnly)]
    public async Task<IActionResult> Report(Guid id, [FromQuery] string? from, [FromQuery] string? to, CancellationToken ct)
    {
        if (queries.ParseRange(from, to) is not { } range) return Fail(AuthCodes.InvalidInput);
        var report = await queries.ReportAsync(await scopes.CurrentAsync(ct), id, range.From, range.To, ct);
        return report is null ? Fail(AuthCodes.UserNotFound) : Ok(report);
    }

    [HttpGet("inactive")]
    [Authorize(Policy = AdminPolicies.SuperAdminOnly)]
    public async Task<IActionResult> Inactive([FromQuery] string? groupId, [FromQuery] int days = 3, CancellationToken ct = default)
    {
        var scope = await scopes.CurrentAsync(ct);
        var (filter, error) = ScopeQueries.Resolve(scope, groupId);
        if (error is not null) return Fail(error == "out_of_scope" ? AuthCodes.OutOfScope : AuthCodes.InvalidInput);
        if (days is < 2 or > 30) return Fail(AuthCodes.InvalidInput);
        return Ok(await queries.InactiveAsync(scope, filter!.Value, days, ct));
    }
}
