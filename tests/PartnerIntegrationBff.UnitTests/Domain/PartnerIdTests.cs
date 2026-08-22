using PartnerIntegrationBff.Domain.Transactions;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Domain;

public sealed class PartnerIdTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryCreate_WithEmptyInput_ReturnsFalse(string? input)
    {
        var created = PartnerId.TryCreate(input, out var partnerId);

        created.ShouldBeFalse();
        partnerId.ShouldBeNull();
    }

    [Fact]
    public void TryCreate_WithTooLongInput_ReturnsFalse()
    {
        var tooLong = new string('a', PartnerId.MaxLength + 1);

        PartnerId.TryCreate(tooLong, out _).ShouldBeFalse();
    }

    [Fact]
    public void TryCreate_WithValidInput_TrimsAndSucceeds()
    {
        var created = PartnerId.TryCreate(" P-1001 ", out var partnerId);

        created.ShouldBeTrue();
        partnerId!.Value.ShouldBe("P-1001");
    }

    [Fact]
    public void Create_WithEmptyInput_Throws() =>
        Should.Throw<ArgumentException>(() => PartnerId.Create(""));
}
