using System.Net;
using System.Net.Http.Json;
using RegalElfajr.Api.Features.Security;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

public class RateLimitingTests
{
    private static HttpClient Client(ApiFactory factory, string ip = "203.0.113.5")
    {
        var client = factory.CreateApiClient();
        client.DefaultRequestHeaders.Add("X-Test-Remote-Ip", ip);
        return client;
    }

    private static Dictionary<string, string?> Limit(string policy, int permits, int? window = null)
    {
        var d = new Dictionary<string, string?> { [$"Security:RateLimits:{policy}:PermitLimit"] = permits.ToString() };
        if (window is not null) d[$"Security:RateLimits:{policy}:WindowSeconds"] = window.ToString();
        return d;
    }

    [Theory]
    [InlineData("login")]
    [InlineData("register")]
    [InlineData("recover")]
    [InlineData("auth-general")]
    [InlineData("sync")]
    public async Task Named_policy_returns_429_with_retry_after_after_the_limit(string policy)
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true, config: Limit(policy, 3, 60));
        using var client = Client(factory);
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/_probe/{policy}", null)).StatusCode);

        var rejected = await client.PostAsync($"/api/_probe/{policy}", null);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(int.TryParse(rejected.Headers.GetValues("Retry-After").Single(), out var retry));
        Assert.InRange(retry, 1, 60);
        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Login_default_is_twenty_per_window()
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true);
        using var client = Client(factory);
        for (var i = 0; i < 20; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/_probe/login", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync("/api/_probe/login", null)).StatusCode);
    }

    [Fact]
    public async Task Global_limit_applies_to_every_request()
    {
        using var factory = new ApiFactory(useSqlite: false, config: Limit("global", 5));
        using var client = Client(factory);
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/health")).StatusCode);
    }

    [Fact]
    public async Task Two_visitors_behind_one_cloudflare_edge_get_two_buckets()
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true, config: Limit("login", 1));
        using var client = Client(factory, "173.245.48.10");

        async Task<HttpStatusCode> Post(string visitor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/_probe/login");
            request.Headers.Add("CF-Connecting-IP", visitor);
            return (await client.SendAsync(request)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.NoContent, await Post("41.33.1.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Post("41.33.1.2"));
        Assert.Equal(HttpStatusCode.NoContent, await Post("41.33.9.9"));
    }

    [Fact]
    public async Task Sync_is_limited_per_user_not_per_ip()
    {
        using var factory = new ApiFactory(probes: true, config: Limit("sync", 1));
        factory.EnsureDatabase();
        using var a = factory.CreateHttpsClient();
        using var b = factory.CreateHttpsClient();
        foreach (var c in new[] { a, b }) c.DefaultRequestHeaders.Add("X-Test-Remote-Ip", "203.0.113.50");

        Assert.Equal(HttpStatusCode.OK, (await a.PostAsync("/api/_probe/sign-in", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await b.PostAsync("/api/_probe/sign-in", null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await a.PostAsync("/api/_probe/sync", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await b.PostAsync("/api/_probe/sync", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await a.PostAsync("/api/_probe/sync", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await b.PostAsync("/api/_probe/sync", null)).StatusCode);
    }

    [Fact]
    public async Task Push_subscribe_is_limited_to_sixty_per_minute()
    {
        using var factory = new ApiFactory(useSqlite: false);
        using var client = Client(factory);
        for (var i = 0; i < 60; i++)
            Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.PutAsJsonAsync("/api/push/subscription", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PutAsJsonAsync("/api/push/subscription", new { })).StatusCode);
    }

    [Fact]
    public void Policy_names_match_the_plan()
    {
        Assert.Equal(
            new[] { "admin", "admin-messages", "auth-general", "global", "groups", "leaderboard", "login", "push", "push-test", "recover", "register", "sync" },
            RateLimitPolicies.All.Order().ToArray());
    }
}
