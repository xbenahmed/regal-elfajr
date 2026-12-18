using Microsoft.AspNetCore.Mvc;

namespace RegalElfajr.Api.Features.Auth;

/// <summary>Stable machine-readable error codes of the auth API (the <c>code</c> extension of the ProblemDetails).</summary>
public static class AuthCodes
{
    public const string InvalidInput = "invalid_input";
    public const string WeakPassword = "weak_password";
    public const string EmailTaken = "email_taken";
    public const string InvalidCredentials = "invalid_credentials";
    public const string LockedOut = "locked_out";
    public const string RateLimited = "rate_limited";
    public const string InvalidRecovery = "invalid_recovery";
    public const string WrongPassword = "wrong_password";
    public const string SuperAdmin = "super_admin";
    public const string OutOfScope = "out_of_scope";
    public const string InvalidCode = "invalid_code";
    public const string TooManyGroups = "too_many_groups";
    public const string GroupCreateLimit = "group_create_limit";
    public const string TooManyRecipients = "too_many_recipients";
    public const string UserNotFound = "user_not_found";
    public const string NotAdmin = "not_admin";
    public const string MonthUnavailable = "month_unavailable";
    public const string NotFinal = "not_final";
    public const string GroupNotFound = "group_not_found";
    public const string EncouragementDailyLimit = "encouragement_daily_limit";
    public const string EncouragementPairLimit = "encouragement_pair_limit";
    public const string EncouragementDisabled = "encouragement_disabled";
    public const string InactiveEncourageDailyLimit = "inactive_encourage_daily_limit";
    public const string TemplateNotFound = "template_not_found";
    public const string ReportNotFound = "report_not_found";
    public const string ReportDailyLimit = "report_daily_limit";
    public const string InvalidRecipientToken = "invalid_recipient_token";
}

/// <summary>A failed account operation: the code, plus an optional wait before trying again.</summary>
public sealed record AuthFailure(string Code, TimeSpan? RetryAfter = null)
{
    public int Status => Code switch
    {
        AuthCodes.EmailTaken or AuthCodes.NotFinal or AuthCodes.EncouragementDisabled => StatusCodes.Status409Conflict,
        AuthCodes.OutOfScope => StatusCodes.Status403Forbidden,
        AuthCodes.InvalidCode or AuthCodes.UserNotFound or AuthCodes.NotAdmin or AuthCodes.MonthUnavailable or AuthCodes.GroupNotFound or AuthCodes.TemplateNotFound or AuthCodes.ReportNotFound => StatusCodes.Status404NotFound,
        AuthCodes.InvalidCredentials => StatusCodes.Status401Unauthorized,
        AuthCodes.LockedOut or AuthCodes.RateLimited or AuthCodes.EncouragementDailyLimit or AuthCodes.EncouragementPairLimit or AuthCodes.InactiveEncourageDailyLimit or AuthCodes.ReportDailyLimit => StatusCodes.Status429TooManyRequests,
        _ => StatusCodes.Status400BadRequest,
    };

    /// <summary>Generic text only: never says which part (email or password) was wrong.</summary>
    public string Title => Code switch
    {
        AuthCodes.InvalidCredentials => "Invalid email or password.",
        AuthCodes.EmailTaken => "This email is already registered.",
        AuthCodes.LockedOut => "Too many failed attempts. Try again later.",
        AuthCodes.RateLimited => "Too many attempts. Try again later.",
        AuthCodes.InvalidRecovery => "The email or recovery code is not valid.",
        AuthCodes.WrongPassword => "The password is not correct.",
        AuthCodes.WeakPassword => "The password is too weak.",
        AuthCodes.SuperAdmin => "This action is not allowed on the super admin account.",
        AuthCodes.OutOfScope => "This is outside your groups.",
        AuthCodes.InvalidCode => "The invite code is not valid.",
        AuthCodes.TooManyGroups => "You are in too many groups.",
        AuthCodes.GroupCreateLimit => "You have reached the maximum number of created groups.",
        AuthCodes.TooManyRecipients => "Too many recipients.",
        AuthCodes.UserNotFound => "No such user.",
        AuthCodes.NotAdmin => "This user is not an admin.",
        AuthCodes.MonthUnavailable => "No rankings exist for that month.",
        AuthCodes.NotFinal => "This month is not finalized yet.",
        AuthCodes.GroupNotFound => "No such group.",
        AuthCodes.EncouragementDailyLimit => "Daily encouragement limit reached.",
        AuthCodes.EncouragementPairLimit => "You already encouraged this member today.",
        AuthCodes.EncouragementDisabled => "This member turned off encouragement messages.",
        AuthCodes.InactiveEncourageDailyLimit => "Inactive encouragement was already sent for this group today.",
        AuthCodes.TemplateNotFound => "No such encouragement template.",
        AuthCodes.ReportNotFound => "No such report.",
        AuthCodes.ReportDailyLimit => "Daily report limit reached.",
        AuthCodes.InvalidRecipientToken => "The recipient link expired or is not valid for this group.",
        _ => "The request is not valid.",
    };

    public ProblemDetails ToProblem()
    {
        var problem = new ProblemDetails { Status = Status, Title = Title };
        problem.Extensions["code"] = Code;
        return problem;
    }
}

/// <summary>Success value or an <see cref="AuthFailure"/>.</summary>
public readonly record struct AuthResult<T>(T? Value, AuthFailure? Failure)
{
    public bool Ok => Failure is null;
    public static implicit operator AuthResult<T>(T value) => new(value, null);
    public static implicit operator AuthResult<T>(AuthFailure failure) => new(default, failure);
}

/// <summary>Model-binding failures as ProblemDetails with a <c>code</c>: weak_password for a short password, else invalid_input.</summary>
public static class AuthModelErrors
{
    private static readonly string[] PasswordFields = ["Password", "NewPassword"];

    public static IActionResult Respond(ActionContext context)
    {
        var passwordOnly = context.ModelState.Where(e => e.Value?.Errors.Count > 0).Select(e => e.Key.Split('.').Last()).All(PasswordFields.Contains);
        var failure = new AuthFailure(passwordOnly ? AuthCodes.WeakPassword : AuthCodes.InvalidInput);
        return new ObjectResult(failure.ToProblem()) { StatusCode = StatusCodes.Status400BadRequest };
    }
}
