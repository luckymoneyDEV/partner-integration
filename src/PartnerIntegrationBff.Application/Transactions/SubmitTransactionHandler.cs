using System.Diagnostics;
using FluentValidation;
using Microsoft.Extensions.Logging;
using PartnerIntegrationBff.Application.Abstractions;
using PartnerIntegrationBff.Domain.Common;
using PartnerIntegrationBff.Domain.Transactions;

namespace PartnerIntegrationBff.Application.Transactions;

/// <summary>Orchestrates the submit use case: validate, deduplicate, verify the partner, publish.</summary>
public sealed class SubmitTransactionHandler(
    IValidator<SubmitTransactionCommand> validator,
    IPartnerVerificationClient verificationClient,
    IMessagePublisher messagePublisher,
    IIdempotencyStore idempotencyStore,
    TimeProvider timeProvider,
    ILogger<SubmitTransactionHandler> logger) : ISubmitTransactionHandler
{
    private const string CurrencyRevalidationFailure =
        "Currency passed validation but could not be constructed. Validation and the domain model have diverged.";

    public async Task<SubmitTransactionResult> HandleAsync(
        SubmitTransactionCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(failure => failure.PropertyName, StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(failure => failure.ErrorMessage).ToArray(),
                    StringComparer.Ordinal);

            logger.LogInformation(
                "Rejected transaction {TransactionReference} from partner {PartnerId}: {ErrorCount} validation error(s).",
                command.TransactionReference,
                command.PartnerId,
                validation.Errors.Count);

            return new SubmitTransactionResult.ValidationFailed(errors);
        }

        // Safe to construct: validation already passed, so a throw here would be a bug, not bad input.
        var reference = TransactionReference.Create(command.TransactionReference);
        var partnerId = PartnerId.Create(command.PartnerId);

        var alreadyProcessed = await idempotencyStore.TryGetAsync(reference, cancellationToken);
        if (alreadyProcessed is { } originalId)
        {
            logger.LogInformation(
                "Transaction {TransactionReference} was already accepted as {TransactionId}; not republishing.",
                reference.Value,
                originalId);

            return new SubmitTransactionResult.AlreadyProcessed(originalId);
        }

        var verification = await verificationClient.VerifyAsync(partnerId, cancellationToken);

        return verification switch
        {
            PartnerVerificationResult.Verified =>
                await PublishAsync(command, partnerId, reference, cancellationToken),

            PartnerVerificationResult.Rejected rejected =>
                Rejected(partnerId, rejected),

            PartnerVerificationResult.Unavailable =>
                Unavailable(partnerId),

            _ => throw new UnreachableException()
        };
    }

    private SubmitTransactionResult.PartnerRejected Rejected(PartnerId partnerId, PartnerVerificationResult.Rejected rejected)
    {
        logger.LogWarning(
            "Partner {PartnerId} was rejected by verification: {Reason}",
            partnerId.Value,
            rejected.Reason);

        return new SubmitTransactionResult.PartnerRejected(rejected.Reason);
    }

    private SubmitTransactionResult.DownstreamUnavailable Unavailable(PartnerId partnerId)
    {
        logger.LogWarning(
            "Partner verification is unavailable; could not verify {PartnerId}.",
            partnerId.Value);

        return new SubmitTransactionResult.DownstreamUnavailable(ErrorCode.PartnerVerificationUnavailable);
    }

    private async Task<SubmitTransactionResult> PublishAsync(
        SubmitTransactionCommand command,
        PartnerId partnerId,
        TransactionReference reference,
        CancellationToken cancellationToken)
    {
        if (!CurrencyCode.TryCreate(command.Currency, out var currency))
        {
            throw new UnreachableException(CurrencyRevalidationFailure);
        }

        var transaction = PartnerTransaction.Accept(
            TransactionId.New(),
            partnerId,
            reference,
            Money.Create(command.Amount, currency!),
            command.Timestamp,
            timeProvider.GetUtcNow());

        var confirmed = await messagePublisher.PublishAsync(transaction, cancellationToken);
        if (!confirmed)
        {
            logger.LogError(
                "Broker did not confirm transaction {TransactionId} for partner {PartnerId}.",
                transaction.Id,
                partnerId.Value);

            return new SubmitTransactionResult.DownstreamUnavailable(ErrorCode.PublishFailed);
        }

        // Only mark queued after a confirmed publish, so a failed publish can't be mistaken for a
        // duplicate on retry.
        transaction.MarkAsQueued();
        await idempotencyStore.SaveAsync(reference, transaction.Id, cancellationToken);

        logger.LogInformation(
            "Queued transaction {TransactionId} ({TransactionReference}) for partner {PartnerId}.",
            transaction.Id,
            reference.Value,
            partnerId.Value);

        return new SubmitTransactionResult.Accepted(transaction.Id);
    }
}
