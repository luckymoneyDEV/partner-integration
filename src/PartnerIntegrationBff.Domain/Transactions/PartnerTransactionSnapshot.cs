namespace PartnerIntegrationBff.Domain.Transactions;

/// <summary>
/// An immutable read-only projection of a <see cref="PartnerTransaction"/>, used by code outside
/// the aggregate that needs to read its data (e.g. to serialize it) without reaching into
/// private state.
/// </summary>
public sealed record PartnerTransactionSnapshot(
    TransactionId Id,
    PartnerId PartnerId,
    TransactionReference Reference,
    Money Amount,
    DateTimeOffset OccurredAt,
    DateTimeOffset AcceptedAt,
    TransactionStatus Status);
