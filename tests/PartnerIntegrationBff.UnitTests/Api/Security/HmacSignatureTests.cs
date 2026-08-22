using System.Text;
using PartnerIntegrationBff.Api.Security;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Api.Security;

public sealed class HmacSignatureTests
{
    private const string Secret = "shared-secret";

    [Fact]
    public void Compute_IsDeterministic_ForTheSameCanonicalRequest()
    {
        var canonical = HmacSignature.BuildCanonicalRequest(
            "POST", "/api/v1/partner/transactions", "P-1001", "1700000000", "{}"u8);

        var first = HmacSignature.Compute(Secret, canonical);
        var second = HmacSignature.Compute(Secret, canonical);

        first.ShouldBe(second);
    }

    [Fact]
    public void BuildCanonicalRequest_ChangingTheBody_ChangesTheSignature()
    {
        var canonicalA = HmacSignature.BuildCanonicalRequest(
            "POST", "/api/v1/partner/transactions", "P-1001", "1700000000", "{\"a\":1}"u8);
        var canonicalB = HmacSignature.BuildCanonicalRequest(
            "POST", "/api/v1/partner/transactions", "P-1001", "1700000000", "{\"a\":2}"u8);

        HmacSignature.Compute(Secret, canonicalA).ShouldNotBe(HmacSignature.Compute(Secret, canonicalB));
    }

    [Fact]
    public void BuildCanonicalRequest_ChangingThePath_ChangesTheSignature()
    {
        var body = "{}"u8;
        var canonicalA = HmacSignature.BuildCanonicalRequest("POST", "/a", "P-1001", "1700000000", body);
        var canonicalB = HmacSignature.BuildCanonicalRequest("POST", "/b", "P-1001", "1700000000", body);

        HmacSignature.Compute(Secret, canonicalA).ShouldNotBe(HmacSignature.Compute(Secret, canonicalB));
    }

    [Fact]
    public void IsMatch_WithTheExpectedSignature_ReturnsTrue()
    {
        var canonical = HmacSignature.BuildCanonicalRequest("POST", "/path", "P-1001", "1700000000", "{}"u8);
        var expected = HmacSignature.Compute(Secret, canonical);

        HmacSignature.IsMatch(expected, expected).ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-the-right-signature")]
    public void IsMatch_WithAWrongOrMissingSignature_ReturnsFalse(string? provided)
    {
        var canonical = HmacSignature.BuildCanonicalRequest("POST", "/path", "P-1001", "1700000000", "{}"u8);
        var expected = HmacSignature.Compute(Secret, canonical);

        HmacSignature.IsMatch(expected, provided).ShouldBeFalse();
    }

    [Fact]
    public void FormatTimestamp_ThenTryParseTimestamp_RoundTrips()
    {
        var original = new DateTimeOffset(2024, 5, 10, 14, 30, 0, TimeSpan.Zero);

        var formatted = HmacSignature.FormatTimestamp(original);
        var parsed = HmacSignature.TryParseTimestamp(formatted, out var timestamp);

        parsed.ShouldBeTrue();
        timestamp.ShouldBe(original);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-number")]
    [InlineData("12.5")]
    public void TryParseTimestamp_WithInvalidInput_ReturnsFalse(string? input) =>
        HmacSignature.TryParseTimestamp(input, out _).ShouldBeFalse();
}
