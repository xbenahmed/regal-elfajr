using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.AccountTestHelpers;

namespace RegalElfajr.Tests.Push;

/// <summary>A push registration is linked to the signed-in user, and only ever to them.</summary>
public sealed class PushLinkTests : IDisposable
{
    private readonly ApiFactory _factory = new(probes: false);
    private readonly HttpClient _client;

    public PushLinkTests()
    {
        _factory.EnsureDatabase();
        _client = _factory.CreateApiClient();
    }

    public void Dispose() { _client.Dispose(); _factory.Dispose(); }

    private const string Endpoint = "https://fcm.googleapis.com/fcm/send/link";
    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static readonly string P256 = B64(new byte[] { 4 }.Concat(Enumerable.Repeat((byte)1, 64)).ToArray());
    private static readonly string Auth = B64(Enumerable.Repeat((byte)2, 16).ToArray());

    private static object Body(string endpoint = Endpoint) => new
    {
        endpoint,
        keys = new { p256dh = P256, auth = Auth },
        governorate = "cairo",
        timeZone = "Africa/Cairo",
        digits = "ar",
        reminders = new { fajr = 30, dhuhr = (int?)null, asr = (int?)null, maghrib = (int?)null, isha = (int?)null },
        fajrLogReminder = false,
    };

    private async Task<PushSubscription> Row()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().PushSubscriptions.AsNoTracking().SingleAsync();
    }

    private Task<HttpResponseMessage> Put(HttpClient c) => c.PutAsJsonAsync("/api/push/subscription", Body());

    [Fact]
    public async Task Anonymous_registration_has_no_user()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await Put(_client)).StatusCode);
        Assert.Null((await Row()).UserId);
    }

    [Fact]
    public async Task A_signed_in_registration_is_linked_and_a_later_anonymous_one_unlinks_it()
    {
        var registered = await _client.RegisterAsync("push@example.com");
        await Put(_client);
        Assert.Equal(registered.User.Id, (await Row()).UserId);

        using var anonymous = _factory.CreateApiClient();
        await Put(anonymous);
        Assert.Null((await Row()).UserId);
    }

    [Fact]
    public async Task Logout_with_the_endpoint_unlinks_it()
    {
        await _client.RegisterAsync("out@example.com");
        await Put(_client);
        await _client.PostAsJsonAsync("/api/auth/logout", new { pushEndpoint = Endpoint });
        Assert.Null((await Row()).UserId);
    }

    [Fact]
    public async Task Logout_never_unlinks_another_users_row()
    {
        var first = await _client.RegisterAsync("one@example.com");
        await Put(_client);

        using var second = _factory.CreateApiClient();
        await second.RegisterAsync("two@example.com");
        await second.PostAsJsonAsync("/api/auth/logout", new { pushEndpoint = Endpoint });
        Assert.Equal(first.User.Id, (await Row()).UserId);
    }

    [Fact]
    public async Task Deleting_the_account_keeps_the_row_anonymous()
    {
        await _client.RegisterAsync("gone@example.com");
        await Put(_client);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsJsonAsync("/api/auth/delete-account", new { password = Password })).StatusCode);
        Assert.Null((await Row()).UserId);
    }

    [Fact]
    public async Task A_cookie_of_a_deleted_user_registers_as_anonymous()
    {
        await _client.RegisterAsync("ghost@example.com");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Users.ExecuteDeleteAsync(); // the cookie is still in the client
        }
        Assert.Equal(HttpStatusCode.NoContent, (await Put(_client)).StatusCode);
        Assert.Null((await Row()).UserId);
    }
}
