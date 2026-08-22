using System.Net.Http.Headers;
using System.Text;
using PartnerIntegrationBff.Api.Security;

namespace PartnerIntegrationBff.IntegrationTests.TestSupport;

/// <summary>
/// Builds a partner request signed exactly the way a real partner's client would sign one —
/// using the same <see cref="HmacSignature"/> the server verifies with, not a reimplementation
/// of it.
/// </summary>
public static class SignedRequestBuilder
{
    private const string JsonMediaType = "application/json";

    /// <summary>Builds a POST request to <paramref name="path"/>, signed for <paramref name="partnerId"/>.</summary>
    public static HttpRequestMessage BuildSignedPost(
        string path,
        string partnerId,
        string secret,
        string jsonBody,
        DateTimeOffset? timestamp = null)
    {
        var body = Encoding.UTF8.GetBytes(jsonBody);
        var effectiveTimestamp = HmacSignature.FormatTimestamp(timestamp ?? DateTimeOffset.UtcNow);

        var canonicalRequest = HmacSignature.BuildCanonicalRequest(
            HttpMethod.Post.Method, path, partnerId, effectiveTimestamp, body);
        var signature = HmacSignature.Compute(secret, canonicalRequest);

        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new ByteArrayContent(body)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(JsonMediaType);
        request.Headers.Add(HmacAuthenticationDefaults.PartnerIdHeaderName, partnerId);
        request.Headers.Add(HmacAuthenticationDefaults.TimestampHeaderName, effectiveTimestamp);
        request.Headers.Add(HmacAuthenticationDefaults.SignatureHeaderName, signature);

        return request;
    }
}
