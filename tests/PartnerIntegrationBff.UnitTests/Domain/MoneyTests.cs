using PartnerIntegrationBff.Domain.Transactions;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Domain;

public sealed class MoneyTests
{
    private static readonly CurrencyCode Usd = CurrencyCode.Create("USD");

    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    [InlineData(-100)]
    public void Create_WithNonPositiveAmount_Throws(decimal amount) =>
        Should.Throw<ArgumentOutOfRangeException>(() => Money.Create(amount, Usd));

    [Fact]
    public void Create_WithNullCurrency_Throws() =>
        Should.Throw<ArgumentNullException>(() => Money.Create(10m, null!));

    [Fact]
    public void Create_WithPositiveAmount_Succeeds()
    {
        var money = Money.Create(250.00m, Usd);

        money.Amount.ShouldBe(250.00m);
        money.Currency.ShouldBe(Usd);
    }

    [Fact]
    public void TryCreate_WithNonPositiveAmount_ReturnsFalse()
    {
        var created = Money.TryCreate(0m, Usd, out var money);

        created.ShouldBeFalse();
        money.ShouldBeNull();
    }
}
