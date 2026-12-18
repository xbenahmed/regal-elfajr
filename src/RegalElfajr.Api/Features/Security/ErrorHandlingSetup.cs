using System.Diagnostics;

namespace RegalElfajr.Api.Features.Security;

/// <summary>
/// Errors leave the API as RFC 9457 ProblemDetails with a traceId and nothing else: no message, type name or stack.
/// In Development the framework's developer page is used instead.
/// </summary>
public static class ErrorHandlingSetup
{
    public static IServiceCollection AddAppErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
        });
        return services;
    }

    public static IApplicationBuilder UseAppErrorHandling(this IApplicationBuilder app)
    {
        if (!app.ApplicationServices.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            app.UseExceptionHandler();
        }

        // Empty 4xx/5xx answers under /api (404, 401, 405 ...) become problem responses too; pages keep their own behaviour.
        return app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/api"), api => api.UseStatusCodePages());
    }
}
