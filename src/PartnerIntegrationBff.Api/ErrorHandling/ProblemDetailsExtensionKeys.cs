namespace PartnerIntegrationBff.Api.ErrorHandling;

/// <summary>Keys used in <see cref="Microsoft.AspNetCore.Mvc.ProblemDetails.Extensions"/> across every error response.</summary>
public static class ProblemDetailsExtensionKeys
{
    public const string ErrorCode = "errorCode";
    public const string TraceId = "traceId";
    public const string ValidationErrors = "errors";
}
