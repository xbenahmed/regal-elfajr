using Microsoft.AspNetCore.Mvc;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Auth;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Shared Hijri month validation and ProblemDetails mapping for member and admin ranking controllers.</summary>
public static class RankingMonthQuery
{
    public static bool TryValidate(int? hy, int? hm, out string? error)
    {
        if (hy is null && hm is null)
        {
            error = null;
            return true;
        }
        if (hy is null || hm is null)
        {
            error = AuthCodes.InvalidInput;
            return false;
        }
        if (hy.Value < HijriCalendar.MinYear || hy.Value > HijriCalendar.MaxYear || hm.Value < 1 || hm.Value > 12)
        {
            error = AuthCodes.InvalidInput;
            return false;
        }
        error = null;
        return true;
    }

    public static IActionResult ToFailureResult(string error)
    {
        var code = error switch
        {
            "future" or AuthCodes.InvalidInput => AuthCodes.InvalidInput,
            AuthCodes.MonthUnavailable => AuthCodes.MonthUnavailable,
            AuthCodes.GroupNotFound => AuthCodes.GroupNotFound,
            AuthCodes.NotFinal => AuthCodes.NotFinal,
            AuthCodes.OutOfScope => AuthCodes.OutOfScope,
            _ => AuthCodes.InvalidInput,
        };
        var failure = new AuthFailure(code);
        return new ObjectResult(failure.ToProblem()) { StatusCode = failure.Status };
    }
}
