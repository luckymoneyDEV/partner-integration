using Microsoft.AspNetCore.Http;
using PartnerIntegrationBff.Api.ErrorHandling;
using PartnerIntegrationBff.Application.Transactions;
using PartnerIntegrationBff.Domain.Common;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Api.ErrorHandling;

public sealed class TransactionProblemDetailsFactoryTests
{
    [Fact]
    public void ForValidationFailed_SetsStatus422AndCarriesFieldErrors()
    {
        var result = new SubmitTransactionResult.ValidationFailed(
            new Dictionary<string, string[]> { ["Amount"] = ["'amount' must be greater than zero."] });

        var problem = TransactionProblemDetailsFactory.ForValidationFailed(result);

        problem.Status.ShouldBe(StatusCodes.Status422UnprocessableEntity);
        problem.Type.ShouldBe(ProblemTypeUris.ValidationFailed);
        problem.Extensions[ProblemDetailsExtensionKeys.ErrorCode].ShouldBe(ErrorCode.ValidationFailed.ToWireCode());
        problem.Extensions[ProblemDetailsExtensionKeys.ValidationErrors].ShouldBe(result.Errors);
    }

    [Fact]
    public void ForPartnerRejected_SetsStatus409AndCarriesTheReason()
    {
        var result = new SubmitTransactionResult.PartnerRejected("Partner not recognised.");

        var problem = TransactionProblemDetailsFactory.ForPartnerRejected(result);

        problem.Status.ShouldBe(StatusCodes.Status409Conflict);
        problem.Type.ShouldBe(ProblemTypeUris.PartnerRejected);
        problem.Detail.ShouldBe("Partner not recognised.");
        problem.Extensions[ProblemDetailsExtensionKeys.ErrorCode].ShouldBe(ErrorCode.PartnerNotVerified.ToWireCode());
    }

    [Theory]
    [InlineData(ErrorCode.PartnerVerificationUnavailable)]
    [InlineData(ErrorCode.PublishFailed)]
    public void ForDownstreamUnavailable_SetsStatus503AndCarriesTheSpecificCode(ErrorCode code)
    {
        var result = new SubmitTransactionResult.DownstreamUnavailable(code);

        var problem = TransactionProblemDetailsFactory.ForDownstreamUnavailable(result);

        problem.Status.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        problem.Type.ShouldBe(ProblemTypeUris.DownstreamUnavailable);
        problem.Extensions[ProblemDetailsExtensionKeys.ErrorCode].ShouldBe(code.ToWireCode());
    }
}
