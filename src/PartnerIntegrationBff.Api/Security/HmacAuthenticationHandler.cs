using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace PartnerIntegrationBff.Api.Security;

/// <summary>Authenticates partner requests against an HMAC-SHA256 signature over the request.</summary>
/// <remarks>
/// Partners send <c>X-Partner-Id</c>, <c>X-Timestamp</c>, and <c>X-Signature</c> — see
/// <see cref="HmacSignature.BuildCanonicalRequest"/> for what gets signed. A real
/// <see cref="AuthenticationHandler{TOptions}"/>, not hand-rolled middleware, so it composes with
/// <c>[Authorize(AuthenticationSchemes = ...)]</c> normally.
/// </remarks>
public sealed class HmacAuthenticationHandler(
    IOptionsMonitor<HmacAuthenticationOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IPartnerSecretStore secretStore,
    TimeProvider timeProvider)
    : AuthenticationHandler<HmacAuthenticationOptions>(options, loggerFactory, encoder)
{
    private const string MissingHeadersReason = "One or more required authentication headers are missing.";
    private const string UnknownPartnerReason = "Partner is not registered for signed requests.";
    private const string MalformedTimestampReason = "Timestamp header is not a valid value.";
    private const string StaleTimestampReason = "Timestamp is outside the accepted window.";
    private const string SignatureMismatchReason = "Signature does not match the request.";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!TryReadHeaders(out var partnerId, out var timestampHeader, out var providedSignature, out var failure))
        {
            return AuthenticateResult.Fail(failure!);
        }

        if (!HmacSignature.TryParseTimestamp(timestampHeader, out var timestamp))
        {
            return AuthenticateResult.Fail(MalformedTimestampReason);
        }

        var now = timeProvider.GetUtcNow();
        var skew = (now - timestamp).Duration();
        if (skew > Options.MaxClockSkew)
        {
            Logger.LogWarning(
                "Rejected request from partner {PartnerId}: timestamp skew {Skew} exceeds {MaxClockSkew}.",
                partnerId,
                skew,
                Options.MaxClockSkew);

            return AuthenticateResult.Fail(StaleTimestampReason);
        }

        var secret = await secretStore.TryGetSecretAsync(partnerId!, Context.RequestAborted);
        if (secret is null)
        {
            Logger.LogWarning("Rejected request from unknown partner {PartnerId}.", partnerId);
            return AuthenticateResult.Fail(UnknownPartnerReason);
        }

        var body = await RequestBodyBuffering.ReadAndRewindAsync(Request, Context.RequestAborted);

        var canonicalRequest = HmacSignature.BuildCanonicalRequest(
            Request.Method,
            Request.Path.Value ?? string.Empty,
            partnerId!,
            timestampHeader!,
            body);

        var expectedSignature = HmacSignature.Compute(secret, canonicalRequest);

        if (!HmacSignature.IsMatch(expectedSignature, providedSignature))
        {
            Logger.LogWarning("Rejected request from partner {PartnerId}: signature mismatch.", partnerId);
            return AuthenticateResult.Fail(SignatureMismatchReason);
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, partnerId!)],
            HmacAuthenticationDefaults.AuthenticationScheme);

        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, HmacAuthenticationDefaults.AuthenticationScheme);

        return AuthenticateResult.Success(ticket);
    }

    private bool TryReadHeaders(
        out string? partnerId,
        out string? timestamp,
        out string? signature,
        out string? failureReason)
    {
        partnerId = Request.Headers[HmacAuthenticationDefaults.PartnerIdHeaderName].FirstOrDefault();
        timestamp = Request.Headers[HmacAuthenticationDefaults.TimestampHeaderName].FirstOrDefault();
        signature = Request.Headers[HmacAuthenticationDefaults.SignatureHeaderName].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(partnerId)
            || string.IsNullOrWhiteSpace(timestamp)
            || string.IsNullOrWhiteSpace(signature))
        {
            failureReason = MissingHeadersReason;
            return false;
        }

        failureReason = null;
        return true;
    }
}
