using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

/// <summary>
/// Deny by default: every endpoint needs a signed-in user unless it is on this list. When M2 adds
/// api/auth/login, api/auth/register and api/auth/recover, add them here, each with its rate-limit policy.
/// </summary>
public class AnonymousEndpointsTests
{
    private static readonly string[] Allowed =
    [
        "api/auth/login",
        "api/auth/logout",
        "api/auth/recover",
        "api/auth/register",
        "api/health",
        "api/push/fajr-logged",
        "api/push/public-key",
        "api/push/subscription",
        "api/push/test",
        "api/push/unsubscribe",
        "api/{**path}",
        "{*path:nonfile}",
    ];

    [Fact]
    public void Only_the_listed_endpoints_allow_anonymous_access()
    {
        using var factory = new ApiFactory(useSqlite: false);
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

        var anonymous = endpoints
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText!.TrimStart('/'))
            .Distinct().Order().ToArray();

        Assert.Equal(Allowed.Order().ToArray(), anonymous);
    }

    [Fact]
    public void Anonymous_push_endpoints_are_rate_limited()
    {
        using var factory = new ApiFactory(useSqlite: false);
        var push = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("api/push", StringComparison.Ordinal));
        Assert.All(push, e => Assert.NotNull(e.Metadata.GetMetadata<EnableRateLimitingAttribute>()));
    }

    [Fact]
    public void Groups_endpoints_require_authentication_and_are_never_anonymous()
    {
        using var factory = new ApiFactory(useSqlite: false);
        var groupEndpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.TrimStart('/').StartsWith("api/groups", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(groupEndpoints);
        Assert.All(groupEndpoints, e => Assert.Null(e.Metadata.GetMetadata<IAllowAnonymous>()));
    }
}
