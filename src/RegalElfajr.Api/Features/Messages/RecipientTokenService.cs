using System.Globalization;
using Microsoft.AspNetCore.DataProtection;

namespace RegalElfajr.Api.Features.Messages;

/// <summary>
/// Produces short-lived opaque tokens for sending anonymous encouragement phrases
/// from a group honor board. Tokens are bound to (groupId, Hijri year, Hijri month, userId)
/// so they cannot be reused across groups, linked between groups, or replayed after expiry.
/// </summary>
public sealed class RecipientTokenService(IDataProtectionProvider protection)
{
    public const string Purpose = "RegalElfajr.RecipientToken.v1";
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(6);

    private readonly ITimeLimitedDataProtector _protector = protection
        .CreateProtector(Purpose)
        .ToTimeLimitedDataProtector();

    public string Protect(Guid groupId, int hy, int hm, Guid userId)
    {
        var payload = $"{groupId:N}|{hy}|{hm}|{userId:N}";
        return _protector.Protect(payload, Lifetime);
    }

    public bool TryUnprotect(string token, Guid expectedGroupId, int expectedHy, int expectedHm, out Guid userId)
    {
        userId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(token)) return false;

        string payload;
        try
        {
            payload = _protector.Unprotect(token);
        }
        catch
        {
            return false;
        }

        var parts = payload.Split('|');
        if (parts.Length != 4) return false;
        if (!Guid.TryParseExact(parts[0], "N", out var groupId) || groupId != expectedGroupId) return false;
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var hy) || hy != expectedHy) return false;
        if (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var hm) || hm != expectedHm) return false;
        if (!Guid.TryParseExact(parts[3], "N", out userId) || userId == Guid.Empty) return false;
        return true;
    }
}
