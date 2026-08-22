namespace PartnerIntegrationBff.Domain.Transactions;

/// <summary>A strictly positive monetary amount together with its currency.</summary>
public sealed record Money
{
    private const string NonPositiveMessage = "Amount must be greater than zero.";

    private Money(decimal amount, CurrencyCode currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }
    public CurrencyCode Currency { get; }

    public static bool TryCreate(decimal amount, CurrencyCode? currency, out Money? money)
    {
        money = null;

        if (amount <= decimal.Zero || currency is null)
        {
            return false;
        }

        money = new Money(amount, currency);
        return true;
    }

    /// <exception cref="ArgumentNullException"><paramref name="currency"/> was <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> was zero or negative.</exception>
    public static Money Create(decimal amount, CurrencyCode currency)
    {
        ArgumentNullException.ThrowIfNull(currency);

        if (amount <= decimal.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, NonPositiveMessage);
        }

        return new Money(amount, currency);
    }

    public override string ToString() => $"{Amount} {Currency}";
}
