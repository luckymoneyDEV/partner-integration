using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PartnerIntegrationBff.Domain.Common;

namespace PartnerIntegrationBff.Api.ErrorHandling;

/// <summary>Catches any exception that escapes the pipeline and formats it as RFC 7807.</summary>
/// <remarks>Reveals nothing about the exception to the caller beyond a trace id — the message and stack trace go to the log only.</remarks>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const string UnexpectedTitle = "An unexpected error occurred.";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        logger.LogError(
            exception,
            "Unhandled exception on {Method} {Path}.",
            httpContext.Request.Method,
            httpContext.Request.Path);

        var problem = new ProblemDetails
        {
            Type = ProblemTypeUris.UnexpectedError,
            Title = UnexpectedTitle,
            Status = StatusCodes.Status500InternalServerError
        };

        problem.Extensions[ProblemDetailsExtensionKeys.ErrorCode] = ErrorCode.Unexpected.ToWireCode();
        problem.Extensions[ProblemDetailsExtensionKeys.TraceId] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = problem.Status.Value;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);

        return true;
    }
}
