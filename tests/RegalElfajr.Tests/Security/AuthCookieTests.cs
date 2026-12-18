using System.Net;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

public class AuthCookieTests
{
    [Fact]
    public async Task Sign_in_sets_a_host_prefixed_secure_httponly_lax_cookie()
    {
        using var factory = new ApiFactory(probes: true);
        factory.EnsureDatabase();
        using var client = factory.CreateHttpsClient();

        var response = await client.PostAsync("/api/_probe/sign-in", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-rf_auth=", StringComparison.Ordinal)).ToLowerInvariant();
        Assert.Contains("secure", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.Contains("path=/", cookie);
        Assert.DoesNotContain("domain=", cookie);
    }

    [Fact]
    public async Task Protected_endpoint_answers_401_not_a_redirect_and_200_with_the_cookie()
    {
        using var factory = new ApiFactory(probes: true);
        factory.EnsureDatabase();

        using var anonymous = factory.CreateHttpsClient();
        var denied = await anonymous.GetAsync("/api/_probe/secret");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        using var signedIn = factory.CreateHttpsClient();
        await signedIn.PostAsync("/api/_probe/sign-in", null);
        Assert.Equal(HttpStatusCode.OK, (await signedIn.GetAsync("/api/_probe/secret")).StatusCode);
    }
}
