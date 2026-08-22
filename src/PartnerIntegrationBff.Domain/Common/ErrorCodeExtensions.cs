namespace PartnerIntegrationBff.Domain.Common;

/// <summary>The single owner of the wire spelling of every <see cref="ErrorCode"/>.</summary>
public static class ErrorCodeExtensions
{
    private const string ValidationFailedCode = "VALIDATION_ERROR";
    private const string PartnerNotVerifiedCode = "PARTNER_NOT_VERIFIED";
    private const string PartnerVerificationUnavailableCode = "PARTNER_VERIFICATION_UNAVAILABLE";
    private const string PublishFailedCode = "PUBLISH_FAILED";
    private const string AuthenticationFailedCode = "AUTHENTICATION_FAILED";
    private const string UnexpectedCode = "UNEXPECTED_ERROR";

    public static string ToWireCode(this ErrorCode errorCode) => errorCode switch
    {
        ErrorCode.ValidationFailed => ValidationFailedCode,
        ErrorCode.PartnerNotVerified => PartnerNotVerifiedCode,
        ErrorCode.PartnerVerificationUnavailable => PartnerVerificationUnavailableCode,
        ErrorCode.PublishFailed => PublishFailedCode,
        ErrorCode.AuthenticationFailed => AuthenticationFailedCode,
        ErrorCode.Unexpected => UnexpectedCode,
        _ => throw new ArgumentOutOfRangeException(nameof(errorCode), errorCode, null)
    };
}
