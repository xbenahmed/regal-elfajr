using System.Buffers.Text;
using System.Text.RegularExpressions;
using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Input checks for push registrations, including the SSRF allow-list for the endpoint host.</summary>
public static partial class PushEndpointValidator
{
    public const string DefaultTimeZone = "Africa/Cairo";

    [GeneratedRegex(@"^[A-Za-z0-9_+\-/]{1,64}$")]
    private static partial Regex TimeZonePattern();

    /// <summary>True for an https URL on an allowed push-service host (no IP literal, user-info or custom port).</summary>
    public static bool IsAllowedEndpoint(string? endpoint, IReadOnlyList<string> allowedHosts)
    {
        if (string.IsNullOrEmpty(endpoint) || endpoint.Length > 2048) return false;
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length > 0) return false;
        if (uri.HostNameType != UriHostNameType.Dns) return false;

        var host = uri.IdnHost.ToLowerInvariant();
        foreach (var allowed in allowedHosts)
        {
            if (allowed.StartsWith('.'))
            {
                if (host.EndsWith(allowed, StringComparison.Ordinal) && host.Length > allowed.Length) return true;
            }
            else if (host == allowed)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>base64url of a 65-byte uncompressed P-256 point (first byte 0x04).</summary>
    public static bool IsValidP256dh(string? value) =>
        TryDecode(value, out var bytes) && bytes.Length == 65 && bytes[0] == 0x04;

    /// <summary>base64url of a 16-byte auth secret.</summary>
    public static bool IsValidAuth(string? value) => TryDecode(value, out var bytes) && bytes.Length == 16;

    public static bool IsValidGovernorate(string? id) => Governorates.Find(id) is not null;

    public static bool AreValidMinutes(RemindersDto r) =>
        new[] { r.Fajr, r.Dhuhr, r.Asr, r.Maghrib, r.Isha }.All(m => m is null || PushReminderData.AllowedMinutes.Contains(m.Value));

    public static bool AreValidAzkar(AzkarRemindersDto? a) =>
        a is null || new[] { a.Am, a.Pm }.All(m => m is null || PushReminderData.AzkarAllowedMinutes.Contains(m.Value));

    /// <summary>Keeps a known IANA zone, otherwise falls back to Africa/Cairo.</summary>
    public static string NormalizeTimeZone(string? timeZone)
    {
        if (string.IsNullOrEmpty(timeZone) || !TimeZonePattern().IsMatch(timeZone)) return DefaultTimeZone;
        return TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out _) ? timeZone : DefaultTimeZone;
    }

    private static bool TryDecode(string? value, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrEmpty(value) || value.Length > 128) return false;
        try
        {
            bytes = Base64Url.DecodeFromChars(value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

/// <summary>Whole-request validation for the push endpoints.</summary>
public static class PushRequestValidation
{
    /// <summary>Returns an error message, or null when the registration is acceptable.</summary>
    public static string? Validate(PushSubscriptionRequest r, IReadOnlyList<string> allowedHosts)
    {
        if (!PushEndpointValidator.IsAllowedEndpoint(r.Endpoint, allowedHosts)) return "endpoint";
        if (!PushEndpointValidator.IsValidP256dh(r.Keys.P256dh)) return "keys.p256dh";
        if (!PushEndpointValidator.IsValidAuth(r.Keys.Auth)) return "keys.auth";
        if (!PushEndpointValidator.IsValidGovernorate(r.Governorate)) return "governorate";
        if (r.Digits is not ("ar" or "latn")) return "digits";
        if (!PushEndpointValidator.AreValidMinutes(r.Reminders)) return "reminders";
        if (!PushEndpointValidator.AreValidAzkar(r.Azkar)) return "azkar";
        if (!string.IsNullOrEmpty(r.ReplacesEndpoint) && !PushEndpointValidator.IsAllowedEndpoint(r.ReplacesEndpoint, allowedHosts))
            return "replacesEndpoint";
        return null;
    }

    /// <summary>Checks the endpoint/auth pair used by unsubscribe, test and fajr-logged.</summary>
    public static bool IsValidPair(string? endpoint, string? auth, IReadOnlyList<string> allowedHosts) =>
        PushEndpointValidator.IsAllowedEndpoint(endpoint, allowedHosts) && PushEndpointValidator.IsValidAuth(auth);
}
