using System.Net;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

public class ErrorHandlingTests
{
    [Theory]
    [InlineData("Testing")]
    [InlineData("Production")]
    public async Task An_exception_becomes_a_problem_response_without_any_detail(string environment)
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true, environment: environment);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/_probe/throw");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("traceId", body);
        foreach (var banned in new[] { "PROBE-SECRET-DETAIL", "InvalidOperationException", " at ", ".cs:line", "Exception" })
            Assert.DoesNotContain(banned, body);
    }

    [Fact]
    public async Task Unknown_api_routes_are_404_problem_responses_but_pages_are_not()
    {
        using var factory = new ApiFactory(useSqlite: false);
        using var client = factory.CreateClient();

        var api = await client.GetAsync("/api/nope");
        Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
        Assert.Equal("application/problem+json", api.Content.Headers.ContentType?.MediaType);

        var page = await client.GetAsync("/today");
        Assert.NotEqual("application/problem+json", page.Content.Headers.ContentType?.MediaType);
    }
}
