namespace PartnerIntegrationBff.Domain.Transactions;

/// <summary>The identity this BFF assigns to an accepted transaction.</summary>
public readonly record struct TransactionId(Guid Value)
{
    public static TransactionId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
