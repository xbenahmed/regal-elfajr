using RegalElfajr.Api.Features.Groups;

namespace RegalElfajr.Tests.Groups;

public class InviteCodesTests
{
    [Fact]
    public void Codes_have_the_expected_format_and_default_prefix()
    {
        Assert.Matches("^[A-Z]{2,6}-[0-9A-HJKMNP-TV-Z]{5}$", InviteCodes.Generate());
        Assert.StartsWith("FJR-", InviteCodes.Generate(null));
        Assert.StartsWith("NOOR-", InviteCodes.Generate("noor"));
        Assert.StartsWith("FJR-", InviteCodes.Generate("x"));
        Assert.StartsWith("FJR-", InviteCodes.Generate("TOOLONGPREFIX"));
        Assert.StartsWith("FJR-", InviteCodes.Generate("AB1"));
    }

    [Fact]
    public void A_thousand_codes_are_distinct() =>
        Assert.Equal(1000, Enumerable.Range(0, 1000).Select(_ => InviteCodes.Generate()).Distinct().Count());

    [Fact]
    public void Normalize_keeps_the_prefix_and_fixes_look_alikes_in_the_suffix()
    {
        Assert.Equal("NOOR-7K2M0", InviteCodes.Normalize(" noor-7k2mo "));
        Assert.Equal("FJR-1111A", InviteCodes.Normalize("fjr-ilL1a"));
        Assert.Equal("NOOR-7K2M0", InviteCodes.Normalize("NO OR - 7K2 M0"));
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("NOOR7K2MQ")] [InlineData("N-7K2MQ")] [InlineData("NOOR-7K2")] [InlineData("NOOR-7K2MQQ")] [InlineData("NOOR-7K2M!")]
    public void Malformed_codes_are_null(string? raw) => Assert.Null(InviteCodes.Normalize(raw));
}
