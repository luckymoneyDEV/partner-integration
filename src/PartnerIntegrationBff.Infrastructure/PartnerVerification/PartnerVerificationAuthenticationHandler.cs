using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;

namespace PartnerIntegrationBff.Infrastructure.PartnerVerification;

/// <summary>Attaches the partner verification API's credential to every outbound request.</summary>
/// <remarks>
/// Registered *after* the resilience handler (see DI registration), which places it *inside* the
/// retry loop — each retry re-asks <see cref="IPartnerVerificationCredentialProvider"/> for a
/// credential, so a future token provider can refresh an expired token between attempts instead
/// of faithfully replaying the same expired one.
/// </remarks>
public sealed class PartnerVerificationAuthenticationHandler(
    IPartnerVerificationCredentialProvider credentialProvider,
    ILogger<PartnerVerificationAuthenticationHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var credential = await credentialProvider.GetCredentialAsync(cancellationToken);
        if (credential is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(credential.Scheme, credential.Parameter);
        }

        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            logger.LogWarning(
                "Partner verification API rejected our credential with {StatusCode}. Check the configured API key.",
                response.StatusCode);
        }

        return response;
    }
}
