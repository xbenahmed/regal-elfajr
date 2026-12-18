using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Rankings;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>Admin monthly rankings inspection and private congratulation sending (scoped via <see cref="IGroupScope"/>).</summary>
[ApiController]
[Authorize(Policy = AdminPolicies.AdminArea)]
[Route("api/admin/rankings")]
[EnableRateLimiting(RateLimitPolicies.Admin)]
[RequestSizeLimit(8192)]
public class AdminRankingsController(RankingService rankings, CongratsService congrats, IGroupScope scopes) : ControllerBase
{
    [HttpGet("{hy:int}/{hm:int}")]
    public async Task<IActionResult> Board(int hy, int hm, [FromQuery] string? groupId, CancellationToken ct)
    {
        if (!RankingMonthQuery.TryValidate(hy, hm, out var monthErr))
        {
            return RankingMonthQuery.ToFailureResult(monthErr!);
        }

        if (groupId == "none")
        {
            return RankingMonthQuery.ToFailureResult(AuthCodes.InvalidInput);
        }

        var scope = await scopes.CurrentAsync(ct);
        var (filter, scopeErr) = ScopeQueries.Resolve(scope, groupId);
        if (scopeErr is not null)
        {
            return RankingMonthQuery.ToFailureResult(scopeErr);
        }

        var (err, board) = await rankings.AdminBoardAsync(scope, filter!.Value.GroupId, hy, hm, ct);
        return err is not null ? RankingMonthQuery.ToFailureResult(err) : Ok(board);
    }

    [HttpPost("{hy:int}/{hm:int}/send-congrats")]
    [EnableRateLimiting(RateLimitPolicies.AdminMessages)]
    public async Task<IActionResult> SendCongrats(int hy, int hm, [FromBody] SendCongratsRequest request, CancellationToken ct)
    {
        if (!RankingMonthQuery.TryValidate(hy, hm, out var monthErr))
        {
            return RankingMonthQuery.ToFailureResult(monthErr!);
        }

        var scope = await scopes.CurrentAsync(ct);
        var (err, res) = await congrats.SendAsync(scope, hy, hm, request.GroupId, ct);
        return err is not null ? RankingMonthQuery.ToFailureResult(err) : Ok(res);
    }
}
