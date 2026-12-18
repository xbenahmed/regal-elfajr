using RegalElfajr.Api.Features.Push;

namespace RegalElfajr.Tests.Push;

public class PushEndpointValidatorTests
{
    private static readonly IReadOnlyList<string> Hosts = PushOptions.DefaultAllowedHosts;

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc")]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc")]
    [InlineData("https://db5p.notify.windows.com/w/?token=abc")]
    [InlineData("https://web.push.apple.com/QabC")]
    [InlineData("https://api.push.apple.com/3/device/abc")]
    public void Allowed_hosts_pass(string endpoint) => Assert.True(PushEndpointValidator.IsAllowedEndpoint(endpoint, Hosts));

    [Theory]
    [InlineData("http://fcm.googleapis.com/fcm/send/abc")]
    [InlineData("https://127.0.0.1/x")]
    [InlineData("https://[::1]/x")]
    [InlineData("https://localhost/x")]
    [InlineData("https://fcm.googleapis.com.evil.com/x")]
    [InlineData("https://evilfcm.googleapis.com/x")]
    [InlineData("https://user:pw@fcm.googleapis.com/x")]
    [InlineData("https://fcm.googleapis.com:8443/x")]
    [InlineData("https://push.services.mozilla.com/x")] // suffix rule needs a sub-domain
    [InlineData("not a url")]
    [InlineData("")]
    public void Disallowed_endpoints_fail(string endpoint) => Assert.False(PushEndpointValidator.IsAllowedEndpoint(endpoint, Hosts));

    [Fact]
    public void Over_long_endpoint_fails() =>
        Assert.False(PushEndpointValidator.IsAllowedEndpoint("https://fcm.googleapis.com/" + new string('a', 2100), Hosts));

    [Fact]
    public void Key_lengths_are_checked()
    {
        var p256dh = Convert.ToBase64String(new byte[] { 4 }.Concat(new byte[64]).ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var auth = Convert.ToBase64String(new byte[16]).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        Assert.True(PushEndpointValidator.IsValidP256dh(p256dh));
        Assert.True(PushEndpointValidator.IsValidAuth(auth));
        Assert.False(PushEndpointValidator.IsValidP256dh(auth));
        Assert.False(PushEndpointValidator.IsValidAuth(p256dh));
        Assert.False(PushEndpointValidator.IsValidP256dh("!!!"));
        var notUncompressed = Convert.ToBase64String(new byte[65]).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        Assert.False(PushEndpointValidator.IsValidP256dh(notUncompressed));
    }

    [Theory]
    [InlineData("Europe/London", "Europe/London")]
    [InlineData("Africa/Cairo", "Africa/Cairo")]
    [InlineData(null, "Africa/Cairo")]
    [InlineData("", "Africa/Cairo")]
    [InlineData("Not/AZone", "Africa/Cairo")]
    [InlineData("../../etc/passwd", "Africa/Cairo")]
    public void Time_zone_is_normalised(string? input, string expected) =>
        Assert.Equal(expected, PushEndpointValidator.NormalizeTimeZone(input));

    [Fact]
    public void Minutes_must_be_allowed_or_null()
    {
        Assert.True(PushEndpointValidator.AreValidMinutes(new RemindersDto { Fajr = 30, Dhuhr = 0, Asr = null }));
        Assert.False(PushEndpointValidator.AreValidMinutes(new RemindersDto { Fajr = 7 }));
        Assert.False(PushEndpointValidator.AreValidMinutes(new RemindersDto { Isha = -5 }));
    }
}
