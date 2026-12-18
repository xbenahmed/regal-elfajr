using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Auth;

namespace RegalElfajr.Tests.Auth;

public class RecoveryCodesTests
{
    private static readonly Regex Format = new("^FJR-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}$");
    private static readonly PasswordHasher<AppUser> Hasher = new();
    private static readonly AppUser User = new() { UserName = "a@example.com" };

    [Fact]
    public void Generated_codes_have_the_format_and_are_distinct()
    {
        var codes = Enumerable.Range(0, 1000).Select(_ => RecoveryCodes.Generate()).ToList();
        Assert.All(codes, c => Assert.Matches(Format, c));
        Assert.Equal(1000, codes.Distinct().Count());
    }

    [Theory]
    [InlineData("FJR-7K2M-9QXA", "FJR-7K2M-9QXA")]
    [InlineData("fjr-7k2m-9qxa", "FJR-7K2M-9QXA")]
    [InlineData(" 7K2M 9QXA ", "FJR-7K2M-9QXA")]
    [InlineData("7K2M9QXA", "FJR-7K2M-9QXA")]
    [InlineData("FJR7K2M9QXA", "FJR-7K2M-9QXA")]
    [InlineData("FJR-7K2M-9QXA ", "FJR-7K2M-9QXA")]
    [InlineData("FJR-OIL0-1100", "FJR-0110-1100")] // O→0, I/L→1
    public void Normalize_accepts_common_typing_variants(string input, string expected) =>
        Assert.Equal(expected, RecoveryCodes.Normalize(input));

    [Theory]
    [InlineData("")]
    [InlineData("FJR-7K2M")]
    [InlineData("FJR-7K2M-9QXAA")]
    [InlineData("FJR-7K2U-9QXA")] // U is not in the alphabet
    [InlineData("hello world")]
    public void Normalize_rejects_bad_input(string input) => Assert.Null(RecoveryCodes.Normalize(input));

    [Fact]
    public void Hash_then_verify_passes_for_the_right_code_in_any_spelling_and_fails_otherwise()
    {
        var code = RecoveryCodes.Generate();
        var hash = RecoveryCodes.Hash(Hasher, User, code);

        Assert.True(RecoveryCodes.Verify(Hasher, User, hash, code));
        Assert.True(RecoveryCodes.Verify(Hasher, User, hash, code.ToLowerInvariant().Replace("-", " ")));
        Assert.False(RecoveryCodes.Verify(Hasher, User, hash, RecoveryCodes.Generate()));
        Assert.False(RecoveryCodes.Verify(Hasher, User, hash, "garbage"));
        Assert.False(RecoveryCodes.Verify(Hasher, User, null, code));
    }

    [Fact]
    public void The_hash_never_contains_the_code()
    {
        var code = RecoveryCodes.Generate();
        var hash = RecoveryCodes.Hash(Hasher, User, code);
        Assert.DoesNotContain(code.Replace("FJR-", "").Replace("-", ""), hash, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Temporary_passwords_are_twelve_unambiguous_characters()
    {
        var p = RecoveryCodes.TemporaryPassword();
        Assert.Equal(12, p.Length);
        Assert.Matches("^[0-9A-HJKMNP-TV-Z]{12}$", p);
        Assert.NotEqual(p, RecoveryCodes.TemporaryPassword());
    }
}
