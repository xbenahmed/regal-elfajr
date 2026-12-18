using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Push;

public sealed class PushApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public PushApiTests()
    {
        _factory.EnsureDatabase();
        _client = _factory.CreateApiClient();
    }

    public void Dispose() { _client.Dispose(); _factory.Dispose(); }

    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static readonly string P256 = B64(new byte[] { 4 }.Concat(Enumerable.Repeat((byte)1, 64)).ToArray());
    private static readonly string Auth1 = B64(Enumerable.Repeat((byte)2, 16).ToArray());
    private static readonly string Auth2 = B64(Enumerable.Repeat((byte)3, 16).ToArray());

    private static object Body(string endpoint = "https://fcm.googleapis.com/fcm/send/abc", string? auth = null, string digits = "ar", int? fajr = 30) => new
    {
        endpoint,
        keys = new { p256dh = P256, auth = auth ?? Auth1 },
        governorate = "cairo",
        timeZone = "Africa/Cairo",
        digits,
        reminders = new { fajr, dhuhr = (int?)null, asr = (int?)null, maghrib = (int?)null, isha = (int?)null },
        fajrLogReminder = false,
    };

    private async Task<int> RowCount()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().PushSubscriptions.CountAsync();
    }

    [Fact]
    public async Task Valid_registration_is_stored_and_a_different_auth_is_forbidden()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PutAsJsonAsync("/api/push/subscription", Body())).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PutAsJsonAsync("/api/push/subscription", Body(fajr: 15))).StatusCode);
        Assert.Equal(1, await RowCount());
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PutAsJsonAsync("/api/push/subscription", Body(auth: Auth2))).StatusCode);
    }

    [Theory]
    [InlineData("https://evil.example.com/x", "ar", 30)]
    [InlineData("https://fcm.googleapis.com.evil.com/x", "ar", 30)]
    [InlineData("https://fcm.googleapis.com/x", "xx", 30)]
    [InlineData("https://fcm.googleapis.com/x", "ar", 7)]
    public async Task Invalid_registrations_are_rejected_with_400(string endpoint, string digits, int fajr)
    {
        var response = await _client.PutAsJsonAsync("/api/push/subscription", Body(endpoint, null, digits, fajr));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await RowCount());
    }

    [Fact]
    public async Task Location_fields_in_the_body_are_ignored_not_stored()
    {
        var body = new Dictionary<string, object?>
        {
            ["endpoint"] = "https://fcm.googleapis.com/fcm/send/abc", ["keys"] = new { p256dh = P256, auth = Auth1 },
            ["governorate"] = "cairo", ["digits"] = "ar", ["reminders"] = new { fajr = 30 }, ["lat"] = 30.1, ["lng"] = 31.2,
        };
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PutAsJsonAsync("/api/push/subscription", body)).StatusCode);
        Assert.Equal(1, await RowCount());
    }

    [Fact]
    public async Task Unsubscribe_always_answers_204_and_deletes_only_with_the_right_auth()
    {
        await _client.PutAsJsonAsync("/api/push/subscription", Body());
        var url = "https://fcm.googleapis.com/fcm/send/abc";
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsJsonAsync("/api/push/unsubscribe", new { endpoint = url, auth = Auth2 })).StatusCode);
        Assert.Equal(1, await RowCount());
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsJsonAsync("/api/push/unsubscribe", new { endpoint = url, auth = Auth1 })).StatusCode);
        Assert.Equal(0, await RowCount());
    }

    [Fact]
    public async Task Test_endpoint_is_503_when_push_is_not_configured()
    {
        await _client.PutAsJsonAsync("/api/push/subscription", Body());
        var response = await _client.PostAsJsonAsync("/api/push/test", new { endpoint = "https://fcm.googleapis.com/fcm/send/abc", auth = Auth1 });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Fajr_logged_answers_204_even_for_unknown_endpoints()
    {
        var response = await _client.PostAsJsonAsync("/api/push/fajr-logged",
            new { endpoint = "https://fcm.googleapis.com/fcm/send/none", auth = Auth1, date = "2026-12-15", logged = true });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
