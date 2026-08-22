namespace PartnerIntegrationBff.Infrastructure.PartnerVerification;

/// <summary>The single owner of the partner verification API's URL shape.</summary>
public static class PartnerVerificationRoutes
{
    public const string PartnerIdRouteParameter = "partnerId";
    public const string BasePath = "api/v1/internal/partner-verification";
    public const string VerifyRouteTemplate = BasePath + "/{" + PartnerIdRouteParameter + "}";

    public static string BuildVerifyPath(string partnerId) =>
        $"{BasePath}/{Uri.EscapeDataString(partnerId)}";
}
