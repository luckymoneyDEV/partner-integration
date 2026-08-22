namespace PartnerIntegrationBff.Application.Transactions;

/// <summary>Raw, not-yet-validated input to the submit-transaction use case.</summary>
public sealed record SubmitTransactionCommand(
    string? PartnerId,
    string? TransactionReference,
    decimal Amount,
    string? Currency,
    DateTimeOffset Timestamp);
