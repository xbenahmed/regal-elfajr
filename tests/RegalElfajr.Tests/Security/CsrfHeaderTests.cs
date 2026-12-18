using System.Net;
using System.Net.Http.Json;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

public sealed class CsrfHeaderTests : IDisposable
{
    private readonly ApiFactory _factory = new(useSqlite: false, probes: true);
    private readonly HttpClient _client;

    public CsrfHeaderTests() => _client = _factory.CreateClient(); // deliberately without the header

    public void Dispose() { _client.Dispose(); _factory.Dispose(); }

    private HttpRequestMessage Request(HttpMethod method, string url, string? header = null)
    {
        var r = new HttpRequestMessage(method, url);
        if (header is not null) r.Headers.Add("X-Requested-With", header);
        return r;
    }

    [Fact]
    public async Task Post_without_the_header_is_rejected_with_a_problem_response()
    {
        var response = await _client.SendAsync(Request(HttpMethod.Post, "/api/_probe/echo"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Post_with_the_header_reaches_the_controller()
    {
        var response = await _client.SendAsync(Request(HttpMethod.Post, "/api/_probe/echo", "XMLHttpRequest"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<Dictionary<string, bool>>())!["ok"]);
    }

    [Fact]
    public async Task The_value_is_compared_case_insensitively_and_other_values_are_rejected()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(Request(HttpMethod.Post, "/api/_probe/echo", "xmlhttprequest"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(Request(HttpMethod.Post, "/api/_probe/echo", "fetch"))).StatusCode);
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Other_unsafe_methods_need_the_header_too(string method)
    {
        var without = await _client.SendAsync(Request(new HttpMethod(method), "/api/_probe/echo"));
        var with = await _client.SendAsync(Request(new HttpMethod(method), "/api/_probe/echo", "XMLHttpRequest"));
        Assert.Equal(HttpStatusCode.BadRequest, without.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, with.StatusCode);
    }

    [Fact]
    public async Task Get_never_needs_the_header()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/_probe/echo")).StatusCode);
    }

    [Fact]
    public async Task Health_and_non_api_paths_are_exempt()
    {
        var health = await _client.SendAsync(Request(HttpMethod.Post, "/api/health"));
        var page = await _client.SendAsync(Request(HttpMethod.Post, "/today"));
        Assert.NotEqual(HttpStatusCode.BadRequest, health.StatusCode);
        Assert.NotEqual(HttpStatusCode.BadRequest, page.StatusCode);
    }

    [Fact]
    public async Task A_cross_site_preflight_gets_no_cors_permission()
    {
        var preflight = Request(HttpMethod.Options, "/api/_probe/echo");
        preflight.Headers.Add("Origin", "https://evil.example");
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "x-requested-with");
        var response = await _client.SendAsync(preflight);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
