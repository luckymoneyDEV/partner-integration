namespace PartnerIntegrationBff.Api.ErrorHandling;

/// <summary>The RFC 7807 <c>type</c> URI for each category of problem this API returns.</summary>
public static class ProblemTypeUris
{
    private const string BasePath = "https://partner-integration-bff.example.com/problems/";

    public const string ValidationFailed = BasePath + "validation-failed";
    public const string PartnerRejected = BasePath + "partner-rejected";
    public const string DownstreamUnavailable = BasePath + "downstream-unavailable";
    public const string AuthenticationFailed = BasePath + "authentication-failed";
    public const string UnexpectedError = BasePath + "unexpected-error";
}
