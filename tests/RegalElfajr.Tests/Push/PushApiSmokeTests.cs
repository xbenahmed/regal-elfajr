using System.Net;
using System.Net.Http.Json;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Push;

public class PushApiSmokeTests
{
    [Fact]
    public async Task App_starts_with_no_keys_and_no_database()
    {
        using var factory = new ApiFactory(useSqlite: false);
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/push/public-key")).StatusCode);
    }

    [Fact]
    public async Task Public_key_is_returned_when_configured()
    {
        using var factory = new ApiFactory(config: new()
        {
            ["Push:PublicKey"] = "PUBKEY", ["Push:PrivateKey"] = "PRIVKEY", ["Push:Subject"] = "mailto:dev@example.com",
        });
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/push/public-key");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("PUBKEY", (await response.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["publicKey"]);
    }
}
