namespace PartnerIntegrationBff.Api.Security;

/// <summary>The wire vocabulary of the partner HMAC scheme.</summary>
public static class HmacAuthenticationDefaults
{
    public const string AuthenticationScheme = "PartnerHmac";
    public const string PartnerIdHeaderName = "X-Partner-Id";
    public const string TimestampHeaderName = "X-Timestamp";
    public const string SignatureHeaderName = "X-Signature";

    /// <summary>
    /// Newline, with fixed-position components, so no component can be crafted to impersonate
    /// the boundary between two others.
    /// </summary>
    public const string CanonicalSeparator = "\n";
}
