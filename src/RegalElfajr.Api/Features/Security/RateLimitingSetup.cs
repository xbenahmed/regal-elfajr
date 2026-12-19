using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace RegalElfajr.Api.Features.Security;

/// <summary>Names of the rate-limit policies. Attach with <c>[EnableRateLimiting(RateLimitPolicies.X)]</c>.</summary>
public static class RateLimitPolicies
{
    public const string Global = "global";
    public const string Push = "push";
    public const string PushTest = "push-test";
    public const string PushDispatch = "push-dispatch";
    public const string Login = "login";
    public const string Register = "register";
    public const string Recover = "recover";
    public const string AuthGeneral = "auth-general";
    public const string Sync = "sync";
    public const string Groups = "groups";
    public const string GroupsCreate = "groups-create";
    public const string Leaderboard = "leaderboard";
    public const string Admin = "admin";
    public const string AdminMessages = "admin-messages";

    public static readonly IReadOnlyList<string> All =
        [Global, Push, PushTest, PushDispatch, Login, Register, Recover, AuthGeneral, Sync, Groups, GroupsCreate, Leaderboard, Admin, AdminMessages];

    /// <summary>
    /// Generous per-IP defaults for CGNAT mobile carriers and shared mosque Wi-Fi; account lockout guards logins per account.
    /// Override with <c>Security:RateLimits:&lt;policy&gt;:PermitLimit|WindowSeconds</c>.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (int Permits, TimeSpan Window)> Defaults =
        new Dictionary<string, (int, TimeSpan)>
        {
            [Global] = (1000, TimeSpan.FromMinutes(1)),
            [Push] = (60, TimeSpan.FromMinutes(1)),
            [PushTest] = (20, TimeSpan.FromMinutes(10)),
            [PushDispatch] = (2, TimeSpan.FromMinutes(1)),
            [Login] = (120, TimeSpan.FromMinutes(5)),
            [Register] = (30, TimeSpan.FromHours(1)),
            [Recover] = (15, TimeSpan.FromMinutes(15)),
            [AuthGeneral] = (60, TimeSpan.FromMinutes(1)),
            [Sync] = (60, TimeSpan.FromMinutes(1)),
            [Groups] = (20, TimeSpan.FromMinutes(15)),
            [GroupsCreate] = (10, TimeSpan.FromMinutes(15)),
            [Leaderboard] = (60, TimeSpan.FromMinutes(1)),
            [Admin] = (120, TimeSpan.FromMinutes(1)),
            [AdminMessages] = (20, TimeSpan.FromMinutes(10)),
        };
}

/// <summary>Rate limiting: a global per-IP limiter plus named policies. 429 + Retry-After on reject.</summary>
public static class RateLimitingSetup
{
    public static IServiceCollection AddAppRateLimiting(this IServiceCollection services)
    {
        services.AddSingleton<RateLimitWarningTracker>();
        services.AddProblemDetails();
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (ctx, ct) =>
            {
                var tracker = ctx.HttpContext.RequestServices.GetService<RateLimitWarningTracker>();
                if (tracker is not null &&
                    tracker.TryRecord(ClientIp(ctx.HttpContext), ctx.HttpContext.Request.Path.Value, out var count, out var ip, out var endpoint))
                {
                    var logger = ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger("RegalElfajr.Security.RateLimiting");
                    logger.LogWarning(
                        "Repeated 429 rate-limit rejections for IP {RemoteIp} on {Endpoint} (count: {Count} in 5m)",
                        ip, endpoint, count);
                }

                var response = ctx.HttpContext.Response;
                var retryAfter = ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry)
                    ? Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds))
                    : 60;
                response.Headers.RetryAfter = retryAfter.ToString();
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                var problems = ctx.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = ctx.HttpContext,
                    ProblemDetails = { Title = "Too many requests", Status = StatusCodes.Status429TooManyRequests },
                });
            };

            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                Partition(http, RateLimitPolicies.Global, $"global:{ClientIp(http)}"));

            foreach (var policy in RateLimitPolicies.All.Where(p => p != RateLimitPolicies.Global && !PerUser.Contains(p)))
            {
                var name = policy;
                o.AddPolicy(name, http => Partition(http, name, $"{name}:{ClientIp(http)}"));
            }

            // Per signed-in user (so one mosque Wi-Fi does not share a bucket); anonymous callers fall back to the IP.
            foreach (var policy in PerUser)
            {
                var name = policy;
                o.AddPolicy(name, http =>
                {
                    var userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                    return Partition(http, name, userId is null ? $"{name}:{ClientIp(http)}" : $"{name}:user:{userId}");
                });
            }
        });
        return services;
    }

    private static readonly string[] PerUser =
        [RateLimitPolicies.Sync, RateLimitPolicies.Groups, RateLimitPolicies.GroupsCreate, RateLimitPolicies.Leaderboard, RateLimitPolicies.Admin, RateLimitPolicies.AdminMessages];

    private static string ClientIp(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static RateLimitPartition<string> Partition(HttpContext http, string policy, string key)
    {
        var (permits, window) = Resolve(http, policy);
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits,
            Window = window,
            QueueLimit = 0,
            AutoReplenishment = true,
        });
    }

    private static (int Permits, TimeSpan Window) Resolve(HttpContext http, string policy)
    {
        var (permits, window) = RateLimitPolicies.Defaults[policy];
        var rules = http.RequestServices.GetService<IOptions<SecurityOptions>>()?.Value.RateLimits;
        if (rules is not null && rules.TryGetValue(policy, out var rule))
        {
            if (rule.PermitLimit is > 0) permits = rule.PermitLimit.Value;
            if (rule.WindowSeconds is > 0) window = TimeSpan.FromSeconds(rule.WindowSeconds.Value);
        }
        return (permits, window);
    }
}
