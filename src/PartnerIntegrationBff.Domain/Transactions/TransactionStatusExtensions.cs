namespace PartnerIntegrationBff.Domain.Transactions;

/// <summary>The single owner of the wire spelling of <see cref="TransactionStatus"/>.</summary>
public static class TransactionStatusExtensions
{
    private const string ReceivedValue = "Received";
    private const string QueuedValue = "Queued";

    public static string ToWireValue(this TransactionStatus status) => status switch
    {
        TransactionStatus.Received => ReceivedValue,
        TransactionStatus.Queued => QueuedValue,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };
}
