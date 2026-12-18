using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Auth;

/// <summary>
/// Recovery codes (format <c>FJR-XXXX-XXXX</c>: 8 Crockford base32 characters, about 40 bits). Shown to the user once, stored
/// only as a hash through Identity's password hasher. Input is forgiving: case, spaces, dashes, a missing FJR prefix and
/// the look-alikes O→0, I/L→1 are all accepted.
/// </summary>
public static class RecoveryCodes
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const string Prefix = "FJR";
    private const int PayloadLength = 8;
    private const int TemporaryPasswordLength = 12;

    public static string Generate()
    {
        var payload = Random(PayloadLength);
        return $"{Prefix}-{payload[..4]}-{payload[4..]}";
    }

    /// <summary>A 12-character temporary password for an admin reset.</summary>
    public static string TemporaryPassword() => Random(TemporaryPasswordLength);

    /// <summary>The canonical <c>FJR-XXXX-XXXX</c> form, or null when the input cannot be a recovery code.</summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;

        var cleaned = new string(input.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();
        if (cleaned.StartsWith(Prefix, StringComparison.Ordinal)) cleaned = cleaned[Prefix.Length..];
        cleaned = cleaned.Replace('O', '0').Replace('I', '1').Replace('L', '1');

        if (cleaned.Length != PayloadLength || cleaned.Any(c => !Alphabet.Contains(c))) return null;
        return $"{Prefix}-{cleaned[..4]}-{cleaned[4..]}";
    }

    public static string Hash(IPasswordHasher<AppUser> hasher, AppUser user, string code) =>
        hasher.HashPassword(user, Normalize(code) ?? code);

    public static bool Verify(IPasswordHasher<AppUser> hasher, AppUser user, string? hash, string? code)
    {
        var normalized = Normalize(code);
        if (hash is null || normalized is null) return false;
        return hasher.VerifyHashedPassword(user, hash, normalized) != PasswordVerificationResult.Failed;
    }

    private static string Random(int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++) chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }
}
