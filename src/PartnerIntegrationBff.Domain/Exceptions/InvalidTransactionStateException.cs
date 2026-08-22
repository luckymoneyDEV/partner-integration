using PartnerIntegrationBff.Domain.Transactions;

namespace PartnerIntegrationBff.Domain.Exceptions;

/// <summary>Raised when a state transition is attempted from a state that does not permit it.</summary>
public sealed class InvalidTransactionStateException : DomainException
{
    public InvalidTransactionStateException(TransactionId transactionId, TransactionStatus from, TransactionStatus to)
        : base($"Transaction '{transactionId}' cannot move from '{from}' to '{to}'.")
    {
        TransactionId = transactionId;
        From = from;
        To = to;
    }

    public TransactionId TransactionId { get; }
    public TransactionStatus From { get; }
    public TransactionStatus To { get; }
}
