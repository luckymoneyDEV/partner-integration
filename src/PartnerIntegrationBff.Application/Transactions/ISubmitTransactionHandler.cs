namespace PartnerIntegrationBff.Application.Transactions;

/// <summary>The single entry point to the submit-transaction use case.</summary>
public interface ISubmitTransactionHandler
{
    Task<SubmitTransactionResult> HandleAsync(SubmitTransactionCommand command, CancellationToken cancellationToken);
}
