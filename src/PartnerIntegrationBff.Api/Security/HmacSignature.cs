using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PartnerIntegrationBff.Api.Security;

/// <summary>Builds and compares partner request signatures.</summary>
/// <remarks>
/// Split out from <see cref="HmacAuthenticationHandler"/> so tests and client SDKs can produce a
/// valid signature with the exact same code the server verifies with.
/// </remarks>
public static class HmacSignature
{
    /// <summary>
    /// The body is hashed rather than included verbatim, so tampering with it also invalidates
    /// the signature without requiring the whole payload to be held in the signed string.
    /// </summary>
    public static string BuildCanonicalRequest(
        string httpMethod,
        string path,
        string partnerId,
        string timestamp,
        ReadOnlySpan<byte> body)
    {
        var bodyHash = Convert.ToBase64String(SHA256.HashData(body));

        return string.Join(
            HmacAuthenticationDefaults.CanonicalSeparator,
            httpMethod.ToUpperInvariant(),
            path,
            partnerId,
            timestamp,
            bodyHash);
    }

    public static string Compute(string sharedSecret, string canonicalRequest)
    {
        var key = Encoding.UTF8.GetBytes(sharedSecret);
        var payload = Encoding.UTF8.GetBytes(canonicalRequest);

        return Convert.ToBase64String(HMACSHA256.HashData(key, payload));
    }

    /// <summary>Constant-time comparison — a plain <c>==</c> leaks timing information a byte at a time.</summary>
    public static bool IsMatch(string expectedSignature, string? providedSignature)
    {
        if (string.IsNullOrEmpty(providedSignature))
        {
            return false;
        }

        var expected = Encoding.UTF8.GetBytes(expectedSignature);
        var provided = Encoding.UTF8.GetBytes(providedSignature);

        return CryptographicOperations.FixedTimeEquals(expected, provided);
    }

    public static string FormatTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

    public static bool TryParseTimestamp(string? value, out DateTimeOffset timestamp)
    {
        timestamp = default;

        if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unixSeconds))
        {
            return false;
        }

        try
        {
            timestamp = DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }
}
