using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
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
    public async Task Login_default_is_cgnat_friendly_and_register_allows_thirty_per_hour()
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true);
        using var client = Client(factory);
        for (var i = 0; i < 120; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/_probe/login", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync("/api/_probe/login", null)).StatusCode);

        using var regClient = Client(factory, "203.0.113.99");
        for (var i = 0; i < 30; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await regClient.PostAsync("/api/_probe/register", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await regClient.PostAsync("/api/_probe/register", null)).StatusCode);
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
    public async Task Distinct_remote_ips_get_distinct_rate_limit_buckets()
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true, config: Limit("login", 1));

        async Task<HttpStatusCode> PostFrom(string ip)
        {
            using var client = Client(factory, ip);
            return (await client.PostAsync("/api/_probe/login", null)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.NoContent, await PostFrom("41.33.1.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await PostFrom("41.33.1.2"));
        Assert.Equal(HttpStatusCode.NoContent, await PostFrom("41.33.9.9"));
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
    public async Task Global_concurrency_limit_returns_503_with_retry_after_and_excludes_health()
    {
        var gate = new HoldGate();
        using var factory = new ApiFactory(
            useSqlite: false,
            probes: true,
            config: new Dictionary<string, string?>
            {
                ["Security:Concurrency:PermitLimit"] = "1",
                ["Security:Concurrency:QueueLimit"] = "0",
                ["Security:Concurrency:RetryAfterSeconds"] = "3",
            },
            services: s => s.AddSingleton(gate));

        using var client = Client(factory);
        var heldTask = client.GetAsync("/api/_probe/hold");
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        try
        {
            var overloaded = await client.GetAsync("/api/_probe/echo");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, overloaded.StatusCode);
            Assert.Equal("3", overloaded.Headers.GetValues("Retry-After").Single());
            Assert.Equal("application/problem+json", overloaded.Content.Headers.ContentType?.MediaType);

            var health = await client.GetAsync("/api/health");
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        }
        finally
        {
            gate.Release.TrySetResult();
        }

        Assert.Equal(HttpStatusCode.OK, (await heldTask).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/_probe/echo")).StatusCode);
    }

    [Fact]
    public void Policy_names_match_the_plan()
    {
        Assert.Equal(
            new[] { "admin", "admin-messages", "auth-general", "global", "groups", "groups-create", "leaderboard", "login", "push", "push-dispatch", "push-test", "recover", "register", "sync" },
            RateLimitPolicies.All.Order().ToArray());
    }
}
