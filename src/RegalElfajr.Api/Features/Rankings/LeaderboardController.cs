using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Monthly leaderboards and personal rankings for signed-in members.</summary>
[ApiController]
[Authorize]
[Route("api")]
[EnableRateLimiting(RateLimitPolicies.Leaderboard)]
[RequestSizeLimit(8192)]
public class LeaderboardController(RankingService rankings) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("leaderboard")]
    public async Task<IActionResult> Global([FromQuery] int? hy, [FromQuery] int? hm, CancellationToken ct)
    {
        if (!RankingMonthQuery.TryValidate(hy, hm, out var err))
        {
            return RankingMonthQuery.ToFailureResult(err!);
        }
        var (serviceErr, board) = await rankings.GlobalAsync(hy, hm, UserId, ct);
        return serviceErr is not null ? RankingMonthQuery.ToFailureResult(serviceErr) : Ok(board);
    }

    [HttpGet("leaderboard/me")]
    public async Task<IActionResult> Mine([FromQuery] int? hy, [FromQuery] int? hm, CancellationToken ct)
    {
        if (!RankingMonthQuery.TryValidate(hy, hm, out var err))
        {
            return RankingMonthQuery.ToFailureResult(err!);
        }
        var (serviceErr, mine) = await rankings.MineAsync(hy, hm, UserId, ct);
        return serviceErr is not null ? RankingMonthQuery.ToFailureResult(serviceErr) : Ok(mine);
    }

    [HttpGet("groups/{id:guid}/leaderboard")]
    public async Task<IActionResult> Group(Guid id, [FromQuery] int? hy, [FromQuery] int? hm, CancellationToken ct)
    {
        if (!RankingMonthQuery.TryValidate(hy, hm, out var err))
        {
            return RankingMonthQuery.ToFailureResult(err!);
        }
        var (serviceErr, board) = await rankings.GroupAsync(id, hy, hm, UserId, ct);
        return serviceErr is not null ? RankingMonthQuery.ToFailureResult(serviceErr) : Ok(board);
    }
}
