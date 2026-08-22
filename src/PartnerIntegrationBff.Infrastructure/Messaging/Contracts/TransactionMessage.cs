using PartnerIntegrationBff.Domain.Transactions;

namespace PartnerIntegrationBff.Infrastructure.Messaging.Contracts;

/// <summary>
/// The message contract published to the broker. Separate from <see cref="PartnerTransaction"/>
/// so the domain model stays free to change shape without breaking downstream consumers.
/// </summary>
/// <param name="Status">
/// Always <c>"Queued"</c> — see <see cref="FromSnapshot"/> for why this isn't read from the
/// snapshot's own status.
/// </param>
public sealed record TransactionMessage(
    int SchemaVersion,
    string TransactionId,
    string PartnerId,
    string TransactionReference,
    decimal Amount,
    string Currency,
    DateTimeOffset OccurredAt,
    DateTimeOffset AcceptedAt,
    string Status)
{
    public const int CurrentSchemaVersion = 1;

    /// <summary>
    /// The snapshot is still <see cref="TransactionStatus.Received"/> here — this message is what
    /// gets published to *request* the broker confirmation that later triggers
    /// <see cref="PartnerTransaction.MarkAsQueued"/>. A message a consumer can read off the queue
    /// is, by definition, queued, so <see cref="Status"/> reports that rather than the snapshot's
    /// not-yet-confirmed field.
    /// </summary>
    public static TransactionMessage FromSnapshot(PartnerTransactionSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return new TransactionMessage(
            CurrentSchemaVersion,
            snapshot.Id.ToString(),
            snapshot.PartnerId.Value,
            snapshot.Reference.Value,
            snapshot.Amount.Amount,
            snapshot.Amount.Currency.Code,
            snapshot.OccurredAt,
            snapshot.AcceptedAt,
            TransactionStatus.Queued.ToWireValue());
    }
}
