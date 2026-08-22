using FluentValidation;
using Microsoft.Extensions.Options;
using PartnerIntegrationBff.Domain.Transactions;

namespace PartnerIntegrationBff.Application.Transactions;

/// <summary>Validation rules from the brief: amount &gt; 0, valid currency, all fields required.</summary>
public sealed class SubmitTransactionCommandValidator : AbstractValidator<SubmitTransactionCommand>
{
    private const string PartnerIdRequiredMessage = "'partnerId' is required.";
    private const string PartnerIdTooLongMessage = "'partnerId' must be at most {MaxLength} characters.";
    private const string ReferenceRequiredMessage = "'transactionReference' is required.";
    private const string ReferenceTooLongMessage = "'transactionReference' must be at most {MaxLength} characters.";
    private const string AmountPositiveMessage = "'amount' must be greater than zero.";
    private const string CurrencyRequiredMessage = "'currency' is required.";
    private const string CurrencyUnsupportedMessage = "'currency' must be a supported ISO 4217 code.";
    private const string TimestampRequiredMessage = "'timestamp' is required.";
    private const string TimestampTooFarFutureMessage = "'timestamp' is too far in the future.";
    private const string TimestampTooOldMessage = "'timestamp' is older than the accepted window.";

    public SubmitTransactionCommandValidator(
        IOptions<TransactionValidationOptions> options,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        var bounds = options.Value;

        RuleFor(command => command.PartnerId)
            .NotEmpty().WithMessage(PartnerIdRequiredMessage)
            .MaximumLength(PartnerId.MaxLength).WithMessage(PartnerIdTooLongMessage);

        RuleFor(command => command.TransactionReference)
            .NotEmpty().WithMessage(ReferenceRequiredMessage)
            .MaximumLength(TransactionReference.MaxLength).WithMessage(ReferenceTooLongMessage);

        RuleFor(command => command.Amount)
            .GreaterThan(decimal.Zero).WithMessage(AmountPositiveMessage);

        RuleFor(command => command.Currency)
            .NotEmpty().WithMessage(CurrencyRequiredMessage)
            .Must(CurrencyCode.IsSupported).WithMessage(CurrencyUnsupportedMessage);

        RuleFor(command => command.Timestamp)
            .NotEqual(default(DateTimeOffset)).WithMessage(TimestampRequiredMessage)
            .Must(timestamp => timestamp <= timeProvider.GetUtcNow() + bounds.MaxClockSkew)
                .WithMessage(TimestampTooFarFutureMessage)
            .Must(timestamp => timestamp >= timeProvider.GetUtcNow() - bounds.MaxTransactionAge)
                .WithMessage(TimestampTooOldMessage);
    }
}
