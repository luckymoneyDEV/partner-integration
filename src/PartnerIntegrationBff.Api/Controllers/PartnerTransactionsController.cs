using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PartnerIntegrationBff.Api.Contracts;
using PartnerIntegrationBff.Api.ErrorHandling;
using PartnerIntegrationBff.Api.Security;
using PartnerIntegrationBff.Application.Transactions;
using PartnerIntegrationBff.Domain.Transactions;

namespace PartnerIntegrationBff.Api.Controllers;

/// <summary>Accepts partner transaction submissions.</summary>
/// <remarks>Pure HTTP mapping — no business logic, and no dependency on Infrastructure types.</remarks>
[ApiController]
[Route("api/v1/partner/transactions")]
[Authorize(AuthenticationSchemes = HmacAuthenticationDefaults.AuthenticationScheme)]
[Produces("application/json")]
public sealed class PartnerTransactionsController(ISubmitTransactionHandler handler) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(SubmitTransactionResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(SubmitTransactionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Submit(
        [FromBody] SubmitTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var command = request.ToCommand();
        var result = await handler.HandleAsync(command, cancellationToken);

        return result switch
        {
            SubmitTransactionResult.Accepted accepted =>
                Accepted(ToResponse(accepted.TransactionId.ToString())),

            SubmitTransactionResult.AlreadyProcessed alreadyProcessed =>
                Ok(ToResponse(alreadyProcessed.TransactionId.ToString())),

            SubmitTransactionResult.ValidationFailed validationFailed =>
                UnprocessableEntity(TransactionProblemDetailsFactory.ForValidationFailed(validationFailed)),

            SubmitTransactionResult.PartnerRejected partnerRejected =>
                Conflict(TransactionProblemDetailsFactory.ForPartnerRejected(partnerRejected)),

            SubmitTransactionResult.DownstreamUnavailable downstreamUnavailable =>
                ServiceUnavailable(downstreamUnavailable),

            _ => throw new UnreachableException($"Unhandled {nameof(SubmitTransactionResult)} case.")
        };
    }

    private static SubmitTransactionResponse ToResponse(string transactionId) =>
        new(transactionId, TransactionStatus.Queued.ToWireValue());

    private ObjectResult ServiceUnavailable(SubmitTransactionResult.DownstreamUnavailable result)
    {
        Response.Headers[RetryAfter.HeaderName] = RetryAfter.DownstreamUnavailableSeconds.ToString();

        return StatusCode(
            StatusCodes.Status503ServiceUnavailable,
            TransactionProblemDetailsFactory.ForDownstreamUnavailable(result));
    }
}
