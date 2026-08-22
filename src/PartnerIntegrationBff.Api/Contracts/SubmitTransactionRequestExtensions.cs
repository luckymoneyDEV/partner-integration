using PartnerIntegrationBff.Application.Transactions;

namespace PartnerIntegrationBff.Api.Contracts;

public static class SubmitTransactionRequestExtensions
{
    public static SubmitTransactionCommand ToCommand(this SubmitTransactionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new SubmitTransactionCommand(
            request.PartnerId,
            request.TransactionReference,
            request.Amount,
            request.Currency,
            request.Timestamp);
    }
}
