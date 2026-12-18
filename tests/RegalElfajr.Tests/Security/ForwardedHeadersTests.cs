using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Features.Security;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

public class ForwardedHeadersTests
{
    private const string Visitor = "41.33.1.2";

    private static async Task<string?> ResolvedIp(ApiFactory factory, string remote, string? cfHeader = Visitor, string? xff = null)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/_probe/ip");
        request.Headers.Add("X-Test-Remote-Ip", remote);
        if (cfHeader is not null) request.Headers.Add("CF-Connecting-IP", cfHeader);
        if (xff is not null) request.Headers.Add("X-Forwarded-For", xff);
        var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Dictionary<string, string?>>())!["ip"];
    }

    [Theory]
    [InlineData("173.245.48.10")]
    [InlineData("2400:cb00::1")]
    [InlineData("::ffff:173.245.48.10")]
    public async Task Header_is_trusted_from_cloudflare_ranges(string remote)
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true);
        Assert.Equal(Visitor, await ResolvedIp(factory, remote));
    }

    [Fact]
    public async Task Header_is_ignored_from_other_senders()
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true);
        Assert.Equal("8.8.8.8", await ResolvedIp(factory, "8.8.8.8"));
    }

    [Fact]
    public async Task Loopback_is_trusted_only_when_configured()
    {
        using (var factory = new ApiFactory(useSqlite: false, probes: true))
            Assert.Equal("127.0.0.1", await ResolvedIp(factory, "127.0.0.1"));

        using var tunnel = new ApiFactory(useSqlite: false, probes: true, config: new() { ["Security:TrustedProxies:0"] = "127.0.0.1" });
        Assert.Equal(Visitor, await ResolvedIp(tunnel, "127.0.0.1"));
    }

    [Fact]
    public async Task X_forwarded_for_alone_is_never_believed()
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true);
        Assert.Equal("173.245.48.10", await ResolvedIp(factory, "173.245.48.10", cfHeader: null, xff: "6.6.6.6"));
    }

    [Fact]
    public async Task Switch_off_means_the_remote_address_is_used()
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true, config: new() { ["Security:ForwardedHeadersEnabled"] = "false" });
        Assert.Equal("173.245.48.10", await ResolvedIp(factory, "173.245.48.10"));
    }

    [Fact]
    public void A_bad_range_fails_the_start_and_names_the_entry()
    {
        using var factory = new ApiFactory(useSqlite: false, probes: true, config: new() { ["Security:CloudflareRanges:0"] = "not-a-cidr" });
        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("not-a-cidr", ex.ToString());
    }

    [Fact]
    public void Configured_ranges_are_sane()
    {
        using var factory = new ApiFactory(useSqlite: false);
        var ranges = factory.Services.GetRequiredService<IOptions<SecurityOptions>>().Value.CloudflareRanges;
        Assert.NotEmpty(ranges);
        var nets = ranges.Select(IPNetwork.Parse).ToList();
        foreach (var private_ in new[] { "127.0.0.1", "10.0.0.1", "172.16.0.1", "192.168.1.1", "::1" })
            Assert.DoesNotContain(nets, n => n.Contains(IPAddress.Parse(private_)));
        foreach (var n in nets)
        {
            var min = n.BaseAddress.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 8 : 16;
            Assert.True(n.PrefixLength >= min, $"{n} is too wide");
        }
    }
}
