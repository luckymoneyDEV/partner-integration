using Microsoft.AspNetCore.Authentication;

namespace PartnerIntegrationBff.Api.Security;

/// <summary>Configuration for the <see cref="HmacAuthenticationHandler"/>.</summary>
public sealed class HmacAuthenticationOptions : AuthenticationSchemeOptions
{
    public const string SectionName = "HmacAuthentication";

    /// <summary>How far a request's <c>X-Timestamp</c> may drift from server time before it's rejected as a replay.</summary>
    public TimeSpan MaxClockSkew { get; set; } = TimeSpan.FromMinutes(5);
}
