using Microsoft.AspNetCore.Mvc;
using PartnerIntegrationBff.Application.Transactions;
using PartnerIntegrationBff.Domain.Common;

namespace PartnerIntegrationBff.Api.ErrorHandling;

/// <summary>Builds the RFC 7807 <see cref="ProblemDetails"/> body for every non-success <see cref="SubmitTransactionResult"/>.</summary>
public static class TransactionProblemDetailsFactory
{
    private const string ValidationTitle = "One or more fields failed validation.";
    private const string PartnerRejectedTitle = "Partner could not be verified.";
    private const string DownstreamUnavailableTitle = "A downstream dependency is temporarily unavailable.";

    public static ProblemDetails ForValidationFailed(SubmitTransactionResult.ValidationFailed result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var problem = new ProblemDetails
        {
            Type = ProblemTypeUris.ValidationFailed,
            Title = ValidationTitle,
            Status = StatusCodes.Status422UnprocessableEntity
        };

        problem.Extensions[ProblemDetailsExtensionKeys.ErrorCode] = ErrorCode.ValidationFailed.ToWireCode();
        problem.Extensions[ProblemDetailsExtensionKeys.ValidationErrors] = result.Errors;

        return problem;
    }

    public static ProblemDetails ForPartnerRejected(SubmitTransactionResult.PartnerRejected result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var problem = new ProblemDetails
        {
            Type = ProblemTypeUris.PartnerRejected,
            Title = PartnerRejectedTitle,
            Detail = result.Reason,
            Status = StatusCodes.Status409Conflict
        };

        problem.Extensions[ProblemDetailsExtensionKeys.ErrorCode] = ErrorCode.PartnerNotVerified.ToWireCode();

        return problem;
    }

    public static ProblemDetails ForDownstreamUnavailable(SubmitTransactionResult.DownstreamUnavailable result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var problem = new ProblemDetails
        {
            Type = ProblemTypeUris.DownstreamUnavailable,
            Title = DownstreamUnavailableTitle,
            Status = StatusCodes.Status503ServiceUnavailable
        };

        problem.Extensions[ProblemDetailsExtensionKeys.ErrorCode] = result.Code.ToWireCode();

        return problem;
    }
}
