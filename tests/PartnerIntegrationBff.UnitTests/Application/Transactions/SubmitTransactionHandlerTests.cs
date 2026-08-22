using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using PartnerIntegrationBff.Application.Abstractions;
using PartnerIntegrationBff.Application.Transactions;
using PartnerIntegrationBff.Domain.Common;
using PartnerIntegrationBff.Domain.Transactions;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Application.Transactions;

/// <summary>
/// Covers every branch of <see cref="SubmitTransactionHandler"/> in isolation: all four
/// dependencies are substitutes, so these tests exercise pure orchestration logic with no HTTP,
/// no broker and no real clock.
/// </summary>
public sealed class SubmitTransactionHandlerTests
{
    private static readonly DateTimeOffset Now = new(2024, 5, 10, 14, 30, 0, TimeSpan.Zero);

    private readonly IValidator<SubmitTransactionCommand> _validator = Substitute.For<IValidator<SubmitTransactionCommand>>();
    private readonly IPartnerVerificationClient _verificationClient = Substitute.For<IPartnerVerificationClient>();
    private readonly IMessagePublisher _messagePublisher = Substitute.For<IMessagePublisher>();
    private readonly IIdempotencyStore _idempotencyStore = Substitute.For<IIdempotencyStore>();
    private readonly FakeTimeProvider _timeProvider = new(Now);

    private readonly SubmitTransactionHandler _handler;

    public SubmitTransactionHandlerTests()
    {
        _handler = new SubmitTransactionHandler(
            _validator,
            _verificationClient,
            _messagePublisher,
            _idempotencyStore,
            _timeProvider,
            NullLogger<SubmitTransactionHandler>.Instance);

        _validator.ValidateAsync(Arg.Any<SubmitTransactionCommand>(), Arg.Any<CancellationToken>())
            .Returns(new ValidationResult());
        _idempotencyStore.TryGetAsync(Arg.Any<TransactionReference>(), Arg.Any<CancellationToken>())
            .Returns((TransactionId?)null);
        _verificationClient.VerifyAsync(Arg.Any<PartnerId>(), Arg.Any<CancellationToken>())
            .Returns(PartnerVerificationResult.Verified.Instance);
        _messagePublisher.PublishAsync(Arg.Any<PartnerTransaction>(), Arg.Any<CancellationToken>())
            .Returns(true);
    }

    private static SubmitTransactionCommand ValidCommand(string reference = "TXN-99823") => new(
        "P-1001", reference, 250.00m, "USD", Now);

    [Fact]
    public async Task HandleAsync_WhenValidationFails_ReturnsValidationFailedAndSkipsEverythingElse()
    {
        var failure = new ValidationFailure(nameof(SubmitTransactionCommand.Amount), "'amount' must be greater than zero.");
        _validator.ValidateAsync(Arg.Any<SubmitTransactionCommand>(), Arg.Any<CancellationToken>())
            .Returns(new ValidationResult([failure]));

        var result = await _handler.HandleAsync(ValidCommand(), CancellationToken.None);

        var validationFailed = result.ShouldBeOfType<SubmitTransactionResult.ValidationFailed>();
        validationFailed.Errors.ContainsKey(nameof(SubmitTransactionCommand.Amount)).ShouldBeTrue();

        await _idempotencyStore.DidNotReceive().TryGetAsync(Arg.Any<TransactionReference>(), Arg.Any<CancellationToken>());
        await _verificationClient.DidNotReceive().VerifyAsync(Arg.Any<PartnerId>(), Arg.Any<CancellationToken>());
        await _messagePublisher.DidNotReceive().PublishAsync(Arg.Any<PartnerTransaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenReferenceAlreadyProcessed_ReturnsAlreadyProcessedAndDoesNotRepublish()
    {
        var originalId = TransactionId.New();
        _idempotencyStore.TryGetAsync(Arg.Any<TransactionReference>(), Arg.Any<CancellationToken>())
            .Returns(originalId);

        var result = await _handler.HandleAsync(ValidCommand(), CancellationToken.None);

        var alreadyProcessed = result.ShouldBeOfType<SubmitTransactionResult.AlreadyProcessed>();
        alreadyProcessed.TransactionId.ShouldBe(originalId);

        await _verificationClient.DidNotReceive().VerifyAsync(Arg.Any<PartnerId>(), Arg.Any<CancellationToken>());
        await _messagePublisher.DidNotReceive().PublishAsync(Arg.Any<PartnerTransaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenPartnerRejected_ReturnsPartnerRejectedAndDoesNotPublish()
    {
        _verificationClient.VerifyAsync(Arg.Any<PartnerId>(), Arg.Any<CancellationToken>())
            .Returns(new PartnerVerificationResult.Rejected("Partner not recognised."));

        var result = await _handler.HandleAsync(ValidCommand(), CancellationToken.None);

        var rejected = result.ShouldBeOfType<SubmitTransactionResult.PartnerRejected>();
        rejected.Reason.ShouldBe("Partner not recognised.");

        await _messagePublisher.DidNotReceive().PublishAsync(Arg.Any<PartnerTransaction>(), Arg.Any<CancellationToken>());
        await _idempotencyStore.DidNotReceive().SaveAsync(Arg.Any<TransactionReference>(), Arg.Any<TransactionId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenVerificationUnavailable_ReturnsDownstreamUnavailableWithVerificationCode()
    {
        _verificationClient.VerifyAsync(Arg.Any<PartnerId>(), Arg.Any<CancellationToken>())
            .Returns(PartnerVerificationResult.Unavailable.Instance);

        var result = await _handler.HandleAsync(ValidCommand(), CancellationToken.None);

        var unavailable = result.ShouldBeOfType<SubmitTransactionResult.DownstreamUnavailable>();
        unavailable.Code.ShouldBe(ErrorCode.PartnerVerificationUnavailable);

        await _messagePublisher.DidNotReceive().PublishAsync(Arg.Any<PartnerTransaction>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenPublishFails_ReturnsDownstreamUnavailableWithPublishCodeAndDoesNotSaveIdempotency()
    {
        _messagePublisher.PublishAsync(Arg.Any<PartnerTransaction>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.HandleAsync(ValidCommand(), CancellationToken.None);

        var unavailable = result.ShouldBeOfType<SubmitTransactionResult.DownstreamUnavailable>();
        unavailable.Code.ShouldBe(ErrorCode.PublishFailed);

        await _idempotencyStore.DidNotReceive().SaveAsync(Arg.Any<TransactionReference>(), Arg.Any<TransactionId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenEverythingSucceeds_ReturnsAcceptedAndSavesIdempotency()
    {
        var result = await _handler.HandleAsync(ValidCommand("TXN-happy"), CancellationToken.None);

        var accepted = result.ShouldBeOfType<SubmitTransactionResult.Accepted>();
        accepted.TransactionId.ShouldNotBe(default);

        await _idempotencyStore.Received(1).SaveAsync(
            Arg.Is<TransactionReference>(r => r.Value == "TXN-happy"),
            accepted.TransactionId,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_PublishesBeforeMarkingQueued_SoAFailedConfirmNeverLeavesAQueuedTransaction()
    {
        // Captured *inside* the publish call, before the handler has a chance to call
        // MarkAsQueued() on the result — proving the sequencing the design relies on: only a
        // broker-confirmed publish is allowed to advance the transaction's state.
        TransactionStatus? statusAtPublishTime = null;
        _messagePublisher
            .PublishAsync(Arg.Do<PartnerTransaction>(t => statusAtPublishTime = t.ToSnapshot().Status), Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await _handler.HandleAsync(ValidCommand(), CancellationToken.None);

        statusAtPublishTime.ShouldBe(TransactionStatus.Received);
        result.ShouldBeOfType<SubmitTransactionResult.Accepted>();
    }
}
