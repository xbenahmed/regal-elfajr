using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace RegalElfajr.Api.Features.Groups;

/// <summary>Group invite codes: <c>PREFIX-XXXXX</c>, a 2–6 letter prefix and 5 Crockford base32 characters (about 25 bits).</summary>
public static partial class InviteCodes
{
    public const string DefaultPrefix = "FJR";
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    [GeneratedRegex("^[A-Za-z]{2,6}$")]
    private static partial Regex PrefixPattern();

    [GeneratedRegex("^([A-Z]{2,6})-([0-9A-Z]{5})$")]
    private static partial Regex CodePattern();

    public static string Generate(string? prefix = null)
    {
        var p = prefix is not null && PrefixPattern().IsMatch(prefix) ? prefix.ToUpperInvariant() : DefaultPrefix;
        Span<char> suffix = stackalloc char[5];
        for (var i = 0; i < suffix.Length; i++) suffix[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return $"{p}-{suffix}";
    }

    /// <summary>Uppercase, spaces removed; O→0, I/L→1 in the suffix only (prefixes such as NOOR contain O). Null when malformed.</summary>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var text = new string(raw.Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();
        var dash = text.IndexOf('-');
        if (dash < 0) return null;
        var suffix = text[(dash + 1)..].Replace('O', '0').Replace('I', '1').Replace('L', '1');
        var code = text[..dash] + "-" + suffix;
        return CodePattern().IsMatch(code) ? code : null;
    }
}
