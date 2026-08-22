using PartnerIntegrationBff.Domain.Transactions;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Domain;

public sealed class CurrencyCodeTests
{
    [Theory]
    [InlineData("USD")]
    [InlineData("usd")]
    [InlineData(" USD ")]
    [InlineData("Eur")]
    public void TryCreate_WithSupportedCode_ReturnsTrueAndNormalizes(string input)
    {
        var created = CurrencyCode.TryCreate(input, out var currency);

        created.ShouldBeTrue();
        currency!.Code.ShouldBe(input.Trim().ToUpperInvariant());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("XXX")]
    [InlineData("US")]
    [InlineData("USDT")]
    public void TryCreate_WithUnsupportedInput_ReturnsFalse(string? input)
    {
        var created = CurrencyCode.TryCreate(input, out var currency);

        created.ShouldBeFalse();
        currency.ShouldBeNull();
    }

    [Fact]
    public void Create_WithUnsupportedCode_Throws() =>
        Should.Throw<ArgumentException>(() => CurrencyCode.Create("ZZZ"));

    [Fact]
    public void IsSupported_MirrorsTryCreate()
    {
        CurrencyCode.IsSupported("USD").ShouldBeTrue();
        CurrencyCode.IsSupported("ZZZ").ShouldBeFalse();
    }
}
