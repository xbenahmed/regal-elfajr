using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

public class SecurityHeadersTests
{
    public const string ExpectedCsp =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self'; " +
        "connect-src 'self'; worker-src 'self'; manifest-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'; object-src 'none'";

    private const string ExpectedPermissions = "geolocation=(self), camera=(), microphone=(), payment=()";

    private static void AssertHeaders(HttpResponseMessage response)
    {
        string One(string name) => Assert.Single(response.Headers.GetValues(name));
        Assert.Equal(ExpectedCsp, One("Content-Security-Policy"));
        Assert.Equal("nosniff", One("X-Content-Type-Options"));
        Assert.Equal("strict-origin-when-cross-origin", One("Referrer-Policy"));
        Assert.Equal("DENY", One("X-Frame-Options"));
        Assert.Equal(ExpectedPermissions, One("Permissions-Policy"));
        Assert.False(response.Headers.Contains("Content-Security-Policy-Report-Only"));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/api/health")]
    [InlineData("/api/nope")]
    public async Task Headers_are_present_on_pages_api_and_404s(string path)
    {
        using var factory = new ApiFactory(useSqlite: false);
        using var client = factory.CreateClient();
        AssertHeaders(await client.GetAsync(path));
    }

    [Fact]
    public async Task Headers_survive_a_500()
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true);
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/_probe/throw");
        Assert.Equal(System.Net.HttpStatusCode.InternalServerError, response.StatusCode);
        AssertHeaders(response);
    }

    [Fact]
    public async Task Hsts_is_sent_over_https_only()
    {
        using var factory = new ApiFactory(useSqlite: false);
        using var https = factory.CreateHttpsClient();
        var secure = await https.GetAsync("/api/health");
        Assert.Equal("max-age=31536000", Assert.Single(secure.Headers.GetValues("Strict-Transport-Security")));

        using var http = factory.CreateClient();
        Assert.False((await http.GetAsync("/api/health")).Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Report_only_mode_swaps_the_csp_header()
    {
        using var factory = new ApiFactory(useSqlite: false, config: new() { ["Security:CspReportOnly"] = "true" });
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/health");
        Assert.False(response.Headers.Contains("Content-Security-Policy"));
        Assert.Equal(ExpectedCsp, Assert.Single(response.Headers.GetValues("Content-Security-Policy-Report-Only")));
    }
}
