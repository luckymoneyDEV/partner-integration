namespace PartnerIntegrationBff.Domain.Common;

/// <summary>Machine-readable failure reasons this service can report.</summary>
public enum ErrorCode
{
    ValidationFailed = 1,
    PartnerNotVerified = 2,
    PartnerVerificationUnavailable = 3,
    PublishFailed = 4,
    AuthenticationFailed = 5,
    Unexpected = 6
}
