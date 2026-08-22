namespace PartnerIntegrationBff.Api.ErrorHandling;

/// <summary>The <c>Retry-After</c> guidance this API gives on a 503.</summary>
public static class RetryAfter
{
    public const string HeaderName = "Retry-After";

    /// <summary>Fixed and conservative — this service doesn't track how long the specific failure will last.</summary>
    public const int DownstreamUnavailableSeconds = 5;
}
