using System.Text.Json.Serialization;

namespace PartnerIntegrationBff.Api.Contracts;

public sealed record SubmitTransactionResponse(
    [property: JsonPropertyName("transactionId")] string TransactionId,
    [property: JsonPropertyName("status")] string Status);
