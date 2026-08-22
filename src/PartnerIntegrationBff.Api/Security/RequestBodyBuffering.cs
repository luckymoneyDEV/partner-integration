namespace PartnerIntegrationBff.Api.Security;

/// <summary>Reads the request body into a buffer that both signature verification and model binding can read.</summary>
public static class RequestBodyBuffering
{
    public static async Task<byte[]> ReadAndRewindAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        request.EnableBuffering();

        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, cancellationToken);
        request.Body.Position = 0;

        return buffer.ToArray();
    }
}
