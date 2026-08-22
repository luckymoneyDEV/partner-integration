using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PartnerIntegrationBff.Application.Abstractions;
using PartnerIntegrationBff.Domain.Transactions;
using PartnerIntegrationBff.Infrastructure.Serialization;
using Polly;

namespace PartnerIntegrationBff.Infrastructure.PartnerVerification;

/// <summary>Calls the partner verification API over HTTP.</summary>
/// <remarks>
/// Registered as an <c>IHttpClientFactory</c> typed client. Retry, timeout, and circuit-breaker
/// logic all live in the pipeline registration, not here — this class only turns an HTTP exchange
/// into a <see cref="PartnerVerificationResult"/>.
/// </remarks>
public sealed class HttpPartnerVerificationClient(
    HttpClient httpClient,
    ILogger<HttpPartnerVerificationClient> logger) : IPartnerVerificationClient
{
    private const string UnknownPartnerReason = "Partner is not recognised by the verification service.";
    private const string RefusedWithoutReason = "Partner was refused by the verification service.";

    public async Task<PartnerVerificationResult> VerifyAsync(
        PartnerId partnerId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(partnerId);

        var path = PartnerVerificationRoutes.BuildVerifyPath(partnerId.Value);

        try
        {
            using var response = await httpClient.GetAsync(path, cancellationToken);

            if (response.StatusCode is HttpStatusCode.NotFound)
            {
                return new PartnerVerificationResult.Rejected(UnknownPartnerReason);
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Partner verification for {PartnerId} returned {StatusCode} after the resilience pipeline was exhausted.",
                    partnerId.Value,
                    response.StatusCode);

                return PartnerVerificationResult.Unavailable.Instance;
            }

            var body = await response.Content
                .ReadFromJsonAsync<PartnerVerificationResponse>(JsonDefaults.Web, cancellationToken);

            if (body is null)
            {
                logger.LogError("Partner verification for {PartnerId} returned an empty body.", partnerId.Value);
                return PartnerVerificationResult.Unavailable.Instance;
            }

            return body.Verified
                ? PartnerVerificationResult.Verified.Instance
                : new PartnerVerificationResult.Rejected(body.Reason ?? RefusedWithoutReason);
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "Partner verification for {PartnerId} returned an unreadable body.", partnerId.Value);
            return PartnerVerificationResult.Unavailable.Instance;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Partner verification for {PartnerId} timed out.", partnerId.Value);
            return PartnerVerificationResult.Unavailable.Instance;
        }
        catch (Exception exception) when (exception is ExecutionRejectedException or HttpRequestException or TimeoutException)
        {
            // ExecutionRejectedException covers both an open circuit and a rejected timeout.
            logger.LogWarning(
                exception,
                "Partner verification is unavailable for {PartnerId}: {Reason}",
                partnerId.Value,
                exception.Message);

            return PartnerVerificationResult.Unavailable.Instance;
        }
    }
}
