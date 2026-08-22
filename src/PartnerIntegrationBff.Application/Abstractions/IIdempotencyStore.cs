using PartnerIntegrationBff.Domain.Transactions;

namespace PartnerIntegrationBff.Application.Abstractions;

/// <summary>Remembers which partner references have already been accepted, to dedupe retries.</summary>
public interface IIdempotencyStore
{
    /// <returns>The original <see cref="TransactionId"/>, or <c>null</c> if the reference is new.</returns>
    Task<TransactionId?> TryGetAsync(TransactionReference reference, CancellationToken cancellationToken);

    Task SaveAsync(TransactionReference reference, TransactionId transactionId, CancellationToken cancellationToken);
}
