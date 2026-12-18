using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace RegalElfajr.Api.Features.Security;

/// <summary>
/// Global API concurrency limiter backed by <see cref="ConcurrencyLimiter"/>.
/// Runs before response compression and authentication so excess load is shed with
/// 503 + Retry-After before allocating DbContext, SecurityStampValidator, or auth state.
/// Excludes /api/health and non-/api static routes.
/// </summary>
public static class ApiConcurrencyLimit
{
    private static readonly ReadOnlyMemory<byte> OverloadBody =
        "{\"title\":\"Service temporarily overloaded\",\"status\":503}"u8.ToArray();

    public static IServiceCollection AddApiConcurrencyLimit(this IServiceCollection services)
    {
        services.AddSingleton(sp =>
        {
            var cfg = sp.GetService<IOptions<SecurityOptions>>()?.Value.Concurrency;
            return new ConcurrencyLimiter(new ConcurrencyLimiterOptions
            {
                PermitLimit = cfg?.PermitLimit is > 0 ? cfg.PermitLimit : 150,
                QueueLimit = cfg?.QueueLimit is >= 0 ? cfg.QueueLimit : 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            });
        });
        return services;
    }

    public static IApplicationBuilder UseApiConcurrencyLimit(this IApplicationBuilder app)
    {
        var limiter = app.ApplicationServices.GetRequiredService<ConcurrencyLimiter>();
        var cfg = app.ApplicationServices.GetService<IOptions<SecurityOptions>>()?.Value.Concurrency;
        var retryAfter = (cfg?.RetryAfterSeconds is > 0 ? cfg.RetryAfterSeconds : 2).ToString();

        return app.Use(async (ctx, next) =>
        {
            var path = ctx.Request.Path;
            if (!path.StartsWithSegments("/api") || path.Equals("/api/health", StringComparison.OrdinalIgnoreCase))
            {
                await next();
                return;
            }

            using var lease = limiter.AttemptAcquire(1);
            if (!lease.IsAcquired)
            {
                ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                ctx.Response.Headers.RetryAfter = retryAfter;
                ctx.Response.ContentType = "application/problem+json";
                await ctx.Response.Body.WriteAsync(OverloadBody, ctx.RequestAborted);
                return;
            }

            await next();
        });
    }
}
