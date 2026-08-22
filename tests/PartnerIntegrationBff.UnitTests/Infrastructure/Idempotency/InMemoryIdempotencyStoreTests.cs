using PartnerIntegrationBff.Domain.Transactions;
using PartnerIntegrationBff.Infrastructure.Idempotency;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Infrastructure.Idempotency;

public sealed class InMemoryIdempotencyStoreTests
{
    private readonly InMemoryIdempotencyStore _store = new();

    [Fact]
    public async Task TryGetAsync_ForAnUnseenReference_ReturnsNull()
    {
        var found = await _store.TryGetAsync(TransactionReference.Create("TXN-unseen"), CancellationToken.None);

        found.ShouldBeNull();
    }

    [Fact]
    public async Task SaveAsync_ThenTryGetAsync_ReturnsTheSavedIdentity()
    {
        var reference = TransactionReference.Create("TXN-1");
        var transactionId = TransactionId.New();

        await _store.SaveAsync(reference, transactionId, CancellationToken.None);
        var found = await _store.TryGetAsync(reference, CancellationToken.None);

        found.ShouldBe(transactionId);
    }

    [Fact]
    public async Task SaveAsync_CalledTwiceForTheSameReference_KeepsTheFirstIdentity()
    {
        var reference = TransactionReference.Create("TXN-race");
        var first = TransactionId.New();
        var second = TransactionId.New();

        await _store.SaveAsync(reference, first, CancellationToken.None);
        await _store.SaveAsync(reference, second, CancellationToken.None);

        var found = await _store.TryGetAsync(reference, CancellationToken.None);

        found.ShouldBe(first);
    }

    [Fact]
    public async Task TryGetAsync_IsCaseSensitive()
    {
        await _store.SaveAsync(TransactionReference.Create("TXN-Mixed"), TransactionId.New(), CancellationToken.None);

        var found = await _store.TryGetAsync(TransactionReference.Create("txn-mixed"), CancellationToken.None);

        found.ShouldBeNull();
    }
}
