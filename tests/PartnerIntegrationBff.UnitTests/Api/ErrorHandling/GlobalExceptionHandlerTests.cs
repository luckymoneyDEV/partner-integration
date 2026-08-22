using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using PartnerIntegrationBff.Api.ErrorHandling;
using PartnerIntegrationBff.Domain.Common;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Api.ErrorHandling;

public sealed class GlobalExceptionHandlerTests
{
    private readonly GlobalExceptionHandler _handler = new(NullLogger<GlobalExceptionHandler>.Instance);

    [Fact]
    public async Task TryHandleAsync_WritesA500ProblemDetailsBodyAndReturnsTrue()
    {
        var context = new DefaultHttpContext
        {
            Response = { Body = new MemoryStream() }
        };

        var handled = await _handler.TryHandleAsync(context, new InvalidOperationException("boom"), CancellationToken.None);

        handled.ShouldBeTrue();
        context.Response.StatusCode.ShouldBe(StatusCodes.Status500InternalServerError);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var body = await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body);

        body.GetProperty("status").GetInt32().ShouldBe(StatusCodes.Status500InternalServerError);
        body.GetProperty(ProblemDetailsExtensionKeys.ErrorCode).GetString().ShouldBe(ErrorCode.Unexpected.ToWireCode());
        body.GetProperty(ProblemDetailsExtensionKeys.TraceId).GetString().ShouldBe(context.TraceIdentifier);
    }

    [Fact]
    public async Task TryHandleAsync_NeverIncludesTheExceptionMessageInTheResponseBody()
    {
        var context = new DefaultHttpContext
        {
            Response = { Body = new MemoryStream() }
        };

        await _handler.TryHandleAsync(
            context, new InvalidOperationException("connection string: super-secret"), CancellationToken.None);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();

        // What goes to the caller is a trace id to look up in logs, not the exception's own
        // text — the message may contain details (connection strings, stack fragments) that are
        // safe to log but not safe to hand back to whoever sent the request that triggered them.
        body.ShouldNotContain("super-secret");
    }
}
