using PartnerIntegrationBff.Domain.Exceptions;

namespace PartnerIntegrationBff.Domain.Transactions;

/// <summary>A transaction submitted by a partner, from acceptance through to being queued.</summary>
/// <remarks>
/// State is private; the only way to change it is <see cref="MarkAsQueued"/>. Callers that need
/// to read the data use <see cref="ToSnapshot"/> rather than exposed properties.
/// </remarks>
public sealed class PartnerTransaction
{
    private readonly PartnerId _partnerId;
    private readonly TransactionReference _reference;
    private readonly Money _amount;
    private readonly DateTimeOffset _occurredAt;
    private readonly DateTimeOffset _acceptedAt;

    private PartnerTransaction(
        TransactionId id,
        PartnerId partnerId,
        TransactionReference reference,
        Money amount,
        DateTimeOffset occurredAt,
        DateTimeOffset acceptedAt)
    {
        Id = id;
        Status = TransactionStatus.Received;
        _partnerId = partnerId;
        _reference = reference;
        _amount = amount;
        _occurredAt = occurredAt;
        _acceptedAt = acceptedAt;
    }

    public TransactionId Id { get; }
    public TransactionStatus Status { get; private set; }

    /// <exception cref="ArgumentNullException">Any reference argument was <c>null</c>.</exception>
    public static PartnerTransaction Accept(
        TransactionId id,
        PartnerId partnerId,
        TransactionReference reference,
        Money amount,
        DateTimeOffset occurredAt,
        DateTimeOffset acceptedAt)
    {
        ArgumentNullException.ThrowIfNull(partnerId);
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(amount);

        return new PartnerTransaction(id, partnerId, reference, amount, occurredAt, acceptedAt);
    }

    /// <exception cref="InvalidTransactionStateException">The transaction was not <see cref="TransactionStatus.Received"/>.</exception>
    public void MarkAsQueued()
    {
        if (Status != TransactionStatus.Received)
        {
            throw new InvalidTransactionStateException(Id, Status, TransactionStatus.Queued);
        }

        Status = TransactionStatus.Queued;
    }

    public PartnerTransactionSnapshot ToSnapshot() =>
        new(Id, _partnerId, _reference, _amount, _occurredAt, _acceptedAt, Status);
}
