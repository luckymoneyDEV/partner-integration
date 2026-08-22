using System.Text.Json.Serialization;

namespace PartnerIntegrationBff.Api.Contracts;

/// <summary>The wire shape of <c>POST /api/v1/partner/transactions</c>.</summary>
public sealed record SubmitTransactionRequest(
    [property: JsonPropertyName("partnerId")] string? PartnerId,
    [property: JsonPropertyName("transactionReference")] string? TransactionReference,
    [property: JsonPropertyName("amount")] decimal Amount,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("timestamp")] DateTimeOffset Timestamp);
