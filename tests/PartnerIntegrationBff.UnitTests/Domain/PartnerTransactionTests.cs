using PartnerIntegrationBff.Domain.Exceptions;
using PartnerIntegrationBff.Domain.Transactions;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Domain;

public sealed class PartnerTransactionTests
{
    private static readonly DateTimeOffset OccurredAt = new(2024, 5, 10, 14, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset AcceptedAt = new(2024, 5, 10, 14, 30, 5, TimeSpan.Zero);

    private static PartnerTransaction CreateAccepted() => PartnerTransaction.Accept(
        TransactionId.New(),
        PartnerId.Create("P-1001"),
        TransactionReference.Create("TXN-99823"),
        Money.Create(250.00m, CurrencyCode.Create("USD")),
        OccurredAt,
        AcceptedAt);

    [Fact]
    public void Accept_StartsInReceivedState()
    {
        var transaction = CreateAccepted();

        transaction.Status.ShouldBe(TransactionStatus.Received);
    }

    [Fact]
    public void MarkAsQueued_FromReceived_TransitionsToQueued()
    {
        var transaction = CreateAccepted();

        transaction.MarkAsQueued();

        transaction.Status.ShouldBe(TransactionStatus.Queued);
    }

    [Fact]
    public void MarkAsQueued_CalledTwice_ThrowsOnSecondCall()
    {
        var transaction = CreateAccepted();
        transaction.MarkAsQueued();

        var exception = Should.Throw<InvalidTransactionStateException>(transaction.MarkAsQueued);

        exception.TransactionId.ShouldBe(transaction.Id);
        exception.From.ShouldBe(TransactionStatus.Queued);
        exception.To.ShouldBe(TransactionStatus.Queued);
    }

    [Fact]
    public void ToSnapshot_ReflectsCurrentState()
    {
        var transaction = CreateAccepted();

        var beforeQueue = transaction.ToSnapshot();
        beforeQueue.Status.ShouldBe(TransactionStatus.Received);
        beforeQueue.Id.ShouldBe(transaction.Id);
        beforeQueue.OccurredAt.ShouldBe(OccurredAt);
        beforeQueue.AcceptedAt.ShouldBe(AcceptedAt);

        transaction.MarkAsQueued();

        transaction.ToSnapshot().Status.ShouldBe(TransactionStatus.Queued);
    }

    [Fact]
    public void Accept_EachCall_AssignsAUniqueIdentity()
    {
        var first = CreateAccepted();
        var second = CreateAccepted();

        first.Id.ShouldNotBe(second.Id);
    }
}
