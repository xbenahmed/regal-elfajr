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
        "api/push/diagnostics",
        "api/push/dispatch",
        "api/push/fajr-logged",
        "api/push/habit-logged",
        "api/push/paused",
        "api/push/public-key",
        "api/push/subscription",
        "api/push/test",
        "api/push/test-scheduled",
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

    [Theory]
    [InlineData("/robots.txt")]
    [InlineData("/wp-login.php")]
    [InlineData("/api/does-not-exist")]
    public async Task Unknown_paths_return_404_instead_of_401(string path)
    {
        using var factory = new ApiFactory();
        factory.EnsureDatabase();
        using var client = factory.CreateApiClient();
        var res = await client.GetAsync(path);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Protected_api_endpoint_still_returns_401_anonymously()
    {
        using var factory = new ApiFactory();
        factory.EnsureDatabase();
        using var client = factory.CreateApiClient();
        var res = await client.GetAsync("/api/groups/mine");
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Spa_route_returns_200_html_or_is_mapped_to_index_html()
    {
        using var factory = new ApiFactory();
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        var spaFallback = endpoints.FirstOrDefault(e => e.RoutePattern.RawText == "{*path:nonfile}");
        Assert.NotNull(spaFallback);
        Assert.NotNull(spaFallback.Metadata.GetMetadata<IAllowAnonymous>());
    }
}
