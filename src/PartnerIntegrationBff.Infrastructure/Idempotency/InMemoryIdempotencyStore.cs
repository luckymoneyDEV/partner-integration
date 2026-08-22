using System.Collections.Concurrent;
using PartnerIntegrationBff.Application.Abstractions;
using PartnerIntegrationBff.Domain.Transactions;

namespace PartnerIntegrationBff.Infrastructure.Idempotency;

/// <summary>Process-local record of which partner references have already been queued.</summary>
/// <remarks>
/// Not persisted across restarts and not shared across replicas — acceptable for a
/// single-instance exercise. Promoting to Redis is a new implementation behind the same
/// <see cref="IIdempotencyStore"/> interface, no change elsewhere.
/// </remarks>
public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly ConcurrentDictionary<string, TransactionId> _processedReferences =
        new(StringComparer.Ordinal);

    public Task<TransactionId?> TryGetAsync(TransactionReference reference, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        cancellationToken.ThrowIfCancellationRequested();

        var found = _processedReferences.TryGetValue(reference.Value, out var transactionId)
            ? transactionId
            : (TransactionId?)null;

        return Task.FromResult(found);
    }

    public Task SaveAsync(TransactionReference reference, TransactionId transactionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        cancellationToken.ThrowIfCancellationRequested();

        // TryAdd, not the indexer: the first identity assigned wins a concurrent race.
        _processedReferences.TryAdd(reference.Value, transactionId);

        return Task.CompletedTask;
    }
}
