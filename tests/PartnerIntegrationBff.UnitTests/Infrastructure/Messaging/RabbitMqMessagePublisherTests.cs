using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PartnerIntegrationBff.Domain.Transactions;
using PartnerIntegrationBff.UnitTests.TestSupport;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Infrastructure.Messaging;

/// <summary>
/// Exercises the registered <c>IMessagePublisher</c> — including its resilience pipeline —
/// against a substituted <see cref="IChannel"/>, so no real broker is required to prove the
/// retry and failure-reporting behaviour.
/// </summary>
public sealed class RabbitMqMessagePublisherTests
{
    private static PartnerTransaction CreateTransaction() => PartnerTransaction.Accept(
        TransactionId.New(),
        PartnerId.Create("P-1001"),
        TransactionReference.Create("TXN-99823"),
        Money.Create(250.00m, CurrencyCode.Create("USD")),
        occurredAt: DateTimeOffset.UtcNow,
        acceptedAt: DateTimeOffset.UtcNow);

    [Fact]
    public async Task PublishAsync_WhenTheBrokerConfirmsImmediately_ReturnsTrue()
    {
        var (publisher, _, provider) = RabbitMqPublisherFactory.Create();
        await using var _ = provider;

        var result = await publisher.PublishAsync(CreateTransaction(), CancellationToken.None);

        result.ShouldBeTrue();
    }

    [Fact]
    public async Task PublishAsync_CallsBasicPublishWithMandatoryTrueAndPersistentDeliveryMode()
    {
        var (publisher, channel, provider) = RabbitMqPublisherFactory.Create();
        await using var _ = provider;

        await publisher.PublishAsync(CreateTransaction(), CancellationToken.None);

        await channel.Received(1).BasicPublishAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            mandatory: true,
            Arg.Is<BasicProperties>(p => p.Persistent),
            Arg.Any<ReadOnlyMemory<byte>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PublishAsync_WhenTheChannelThrowsFewerTimesThanTheRetryBudget_SucceedsAfterRetrying()
    {
        var (publisher, channel, provider) = RabbitMqPublisherFactory.Create(maxRetryAttempts: 2);
        await using var _ = provider;

        channel
            .BasicPublishAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(),
                Arg.Any<BasicProperties>(), Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => throw new AlreadyClosedException(new ShutdownEventArgs(
                    ShutdownInitiator.Peer, 0, "simulated", CancellationToken.None)),
                _ => default(ValueTask));

        var result = await publisher.PublishAsync(CreateTransaction(), CancellationToken.None);

        result.ShouldBeTrue();
    }

    [Fact]
    public async Task PublishAsync_WhenTheChannelKeepsThrowing_ReturnsFalseInsteadOfThrowing()
    {
        var (publisher, channel, provider) = RabbitMqPublisherFactory.Create(maxRetryAttempts: 1);
        await using var _ = provider;

        channel
            .BasicPublishAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(),
                Arg.Any<BasicProperties>(), Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>())
            .ThrowsAsyncForAnyArgs(_ => new AlreadyClosedException(new ShutdownEventArgs(
                ShutdownInitiator.Peer, 0, "simulated outage", CancellationToken.None)));

        var result = await publisher.PublishAsync(CreateTransaction(), CancellationToken.None);

        result.ShouldBeFalse();
    }

    [Fact]
    public async Task PublishAsync_WhenTheMessageIsUnroutable_ReturnsFalseWithoutRetrying()
    {
        var (publisher, channel, provider) = RabbitMqPublisherFactory.Create(maxRetryAttempts: 3);
        await using var _ = provider;

        var callCount = 0;
        channel
            .BasicPublishAsync(
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<bool>(),
                Arg.Any<BasicProperties>(), Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                throw new PublishReturnException(1, "unroutable", "exchange", "routing-key", 312, "NO_ROUTE");
            });

        var result = await publisher.PublishAsync(CreateTransaction(), CancellationToken.None);

        result.ShouldBeFalse();

        // A deterministic routing failure will not resolve on retry, so the pipeline must not
        // burn its budget retrying it.
        callCount.ShouldBe(1);
    }
}
