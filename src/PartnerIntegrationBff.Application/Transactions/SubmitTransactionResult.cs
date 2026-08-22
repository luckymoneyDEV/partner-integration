using PartnerIntegrationBff.Domain.Common;
using PartnerIntegrationBff.Domain.Transactions;

namespace PartnerIntegrationBff.Application.Transactions;

/// <summary>
/// Every outcome the submit use case can produce. Expected business outcomes are values, not
/// exceptions — exceptions are reserved for genuinely unexpected faults.
/// </summary>
public abstract record SubmitTransactionResult
{
    private SubmitTransactionResult()
    {
    }

    public sealed record Accepted(TransactionId TransactionId) : SubmitTransactionResult;

    /// <summary>This reference was already accepted; no second message was published.</summary>
    public sealed record AlreadyProcessed(TransactionId TransactionId) : SubmitTransactionResult;

    public sealed record ValidationFailed(IReadOnlyDictionary<string, string[]> Errors) : SubmitTransactionResult;

    public sealed record PartnerRejected(string Reason) : SubmitTransactionResult;

    /// <summary>A downstream dependency's resilience budget was exhausted.</summary>
    public sealed record DownstreamUnavailable(ErrorCode Code) : SubmitTransactionResult;
}
