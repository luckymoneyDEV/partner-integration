using System.Net;

namespace PartnerIntegrationBff.Infrastructure.Resilience;

/// <summary>The single definition of "this HTTP response is worth retrying".</summary>
public static class TransientHttpFailure
{
    public static bool IsTransient(HttpStatusCode statusCode) =>
        statusCode >= HttpStatusCode.InternalServerError
        || statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;

    public static bool IsTransient(HttpResponseMessage? response) =>
        response is not null && IsTransient(response.StatusCode);
}
