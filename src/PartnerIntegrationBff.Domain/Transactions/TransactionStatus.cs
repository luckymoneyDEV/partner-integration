namespace PartnerIntegrationBff.Domain.Transactions;

/// <summary>The lifecycle states a <see cref="PartnerTransaction"/> can occupy inside this BFF.</summary>
public enum TransactionStatus
{
    /// <summary>Accepted and validated, not yet handed to the broker.</summary>
    Received = 1,

    /// <summary>Published to the broker with a publisher confirm.</summary>
    Queued = 2
}
