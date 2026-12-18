using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Features.Logs;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.AccountTestHelpers;

namespace RegalElfajr.Tests.Logs;

public sealed class SyncApiTests : IDisposable
{
    private readonly ApiFactory _factory = new(probes: false);
    private readonly HttpClient _client;

    public SyncApiTests()
    {
        _factory.EnsureDatabase();
        _client = _factory.CreateApiClient();
    }

    public void Dispose() { _client.Dispose(); _factory.Dispose(); }

    private static object Log(string habit, int value) => new
    {
        date = DateTimeOffset.UtcNow.AddHours(2).ToString("yyyy-MM-dd"),
        habitKey = habit,
        value,
        updatedAt = DateTimeOffset.UtcNow.AddMinutes(-1),
    };

    [Fact]
    public async Task Sync_needs_a_session()
    {
        var response = await _client.PostAsJsonAsync("/api/sync", new { cursor = (string?)null, logs = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_round_trip_after_register_stores_and_returns_the_log()
    {
        var registered = await _client.RegisterAsync("sync@example.com");
        var result = await _client.SyncAsync(new { cursor = (string?)null, timeZone = "Africa/Cairo", logs = new[] { Log("fajr", 2) } });
        Assert.Equal("1", result.Cursor);
        Assert.Equal(2, Assert.Single(result.Logs).Value);
        Assert.Single(await LogsOf(_factory, registered.User.Id));
    }

    [Fact]
    public async Task More_than_500_logs_is_a_400()
    {
        await _client.RegisterAsync("many@example.com");
        var logs = Enumerable.Range(0, 501).Select(_ => Log("fajr", 1)).ToArray();
        var response = await _client.PostAsJsonAsync("/api/sync", new { cursor = (string?)null, logs });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // TestServer does not enforce body limits, so check that the endpoint carries the 256 KB limit Kestrel enforces.
    [Fact]
    public void The_sync_endpoint_has_a_256_KB_body_limit()
    {
        var endpoint = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>().Single(e => e.RoutePattern.RawText == "api/sync");
        Assert.Equal(262144, endpoint.Metadata.GetMetadata<IRequestSizeLimitMetadata>()?.MaxRequestBodySize);
    }

    [Fact]
    public async Task Sync_returns_HijriOffset_zero_then_one_after_superadmin_update()
    {
        await _client.RegisterAsync("offset@example.com");
        var first = await _client.SyncAsync(new { cursor = (string?)null, logs = Array.Empty<object>() });
        Assert.Equal(0, first.HijriOffset);

        var super = _factory.CreateApiClient();
        var s = await super.RegisterAsync("super-offset@example.com");
        await GroupTestHelpers.MakeSuperAdminAsync(_factory, s.User.Id);
        Assert.Equal(HttpStatusCode.OK,
            (await super.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = 1 })).StatusCode);

        var second = await _client.SyncAsync(new { cursor = first.Cursor, logs = Array.Empty<object>() });
        Assert.Equal(1, second.HijriOffset);
    }
}
