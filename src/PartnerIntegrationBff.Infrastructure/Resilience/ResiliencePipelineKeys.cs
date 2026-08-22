namespace PartnerIntegrationBff.Infrastructure.Resilience;

/// <summary>Names this service's Polly pipelines are registered and resolved under.</summary>
public static class ResiliencePipelineKeys
{
    public const string PartnerVerification = "partner-verification";
    public const string MessagePublish = "message-publish";
}
