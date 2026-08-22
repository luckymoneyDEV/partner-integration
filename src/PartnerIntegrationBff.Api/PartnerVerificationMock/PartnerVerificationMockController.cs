using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PartnerIntegrationBff.Infrastructure.PartnerVerification;

namespace PartnerIntegrationBff.Api.PartnerVerificationMock;

/// <summary>A dummy partner verification API, standing in for the third party's real service.</summary>
/// <remarks>
/// Called over real HTTP (not in-process) so the resilience pipeline exercises genuine HTTP
/// semantics. Unauthenticated: it plays the part of a third party's public API.
/// </remarks>
[ApiController]
[Route(PartnerVerificationRoutes.BasePath)]
public sealed class PartnerVerificationMockController(
    IOptionsMonitor<MockVerificationOptions> options,
    ILogger<PartnerVerificationMockController> logger) : ControllerBase
{
    private const string SimulatedTimeoutMessage = "Simulated partner verification timeout.";
    private const string RejectedReason = "Partner is not registered with the verification service.";

    [HttpGet($"{{{PartnerVerificationRoutes.PartnerIdRouteParameter}}}")]
    [ProducesResponseType(typeof(PartnerVerificationResponse), StatusCodes.Status200OK)]
    public ActionResult<PartnerVerificationResponse> Verify(string partnerId)
    {
        if (Random.Shared.NextDouble() < options.CurrentValue.SimulatedTimeoutProbability)
        {
            logger.LogDebug("Simulating a verification timeout for partner {PartnerId}.", partnerId);
            throw new TimeoutException(SimulatedTimeoutMessage);
        }

        if (options.CurrentValue.RejectedPartnerIds.Contains(partnerId, StringComparer.Ordinal))
        {
            return Ok(new PartnerVerificationResponse(partnerId, Verified: false, RejectedReason));
        }

        return Ok(new PartnerVerificationResponse(partnerId, Verified: true, Reason: null));
    }
}
