namespace RegalElfajr.Api.Features.Security;

/// <summary>
/// CSRF protection without tokens: unsafe /api calls must carry <c>X-Requested-With: XMLHttpRequest</c>. A browser cannot
/// add a custom header to a cross-site request without a CORS preflight, and this API answers none. NEVER add a CORS policy.
/// Exempt: safe methods, non-/api paths and /api/health.
/// </summary>
public static class ApiHeaderCheck
{
    public const string HeaderName = "X-Requested-With";
    public const string HeaderValue = "XMLHttpRequest";

    public static IApplicationBuilder UseApiHeaderCheck(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            if (RequiresHeader(request) && !string.Equals(request.Headers[HeaderName].ToString(), HeaderValue, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                var problems = context.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context,
                    ProblemDetails = { Title = "Missing or invalid X-Requested-With header", Status = StatusCodes.Status400BadRequest },
                });
                return;
            }
            await next(context);
        });

    private static bool RequiresHeader(HttpRequest request) =>
        !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) && !HttpMethods.IsOptions(request.Method)
        && !HttpMethods.IsTrace(request.Method)
        && request.Path.StartsWithSegments("/api")
        && !request.Path.Equals("/api/health", StringComparison.OrdinalIgnoreCase);
}
