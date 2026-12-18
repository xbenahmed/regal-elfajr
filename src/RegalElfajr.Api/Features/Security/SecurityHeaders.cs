using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.Options;

namespace RegalElfajr.Api.Features.Security;

/// <summary>
/// CSP, HSTS and the usual browser headers. The CSP has zero inline script (the theme bootstrap lives in
/// public/theme-init.js and production builds use inlineCritical: false), so no nonce or hash is needed.
/// style-src keeps 'unsafe-inline' because Angular injects component styles.
/// </summary>
public static class SecurityHeaders
{
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self'; " +
        "connect-src 'self'; worker-src 'self'; manifest-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'; object-src 'none'";

    public const string PermissionsPolicy = "geolocation=(self), camera=(), microphone=(), payment=()";

    public static IServiceCollection AddAppSecurityHeaders(this IServiceCollection services)
    {
        // One year; no includeSubDomains / preload until the production domain is chosen.
        services.AddHsts(o =>
        {
            o.MaxAge = TimeSpan.FromDays(365);
            o.IncludeSubDomains = false;
            o.Preload = false;
        });
        return services;
    }

    public static IApplicationBuilder UseAppSecurityHeaders(this IApplicationBuilder app)
    {
        var security = app.ApplicationServices.GetRequiredService<IOptions<SecurityOptions>>().Value;
        var cspHeader = security.CspReportOnly ? "Content-Security-Policy-Report-Only" : "Content-Security-Policy";

        if (!app.ApplicationServices.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            app.UseHsts(); // only emits on HTTPS requests
        }

        // OnStarting, so the headers also reach responses that UseExceptionHandler rewrites.
        return app.Use((context, next) =>
        {
            var response = context.Response;
            response.OnStarting(() =>
            {
                var headers = response.Headers;
                headers[cspHeader] = ContentSecurityPolicy;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["X-Frame-Options"] = "DENY";
                headers["Permissions-Policy"] = PermissionsPolicy;
                return Task.CompletedTask;
            });
            return next(context);
        });
    }
}
