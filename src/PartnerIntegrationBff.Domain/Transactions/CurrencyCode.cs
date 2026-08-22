using System.Collections.Frozen;

namespace PartnerIntegrationBff.Domain.Transactions;

/// <summary>An ISO 4217 currency code that this service accepts.</summary>
public sealed record CurrencyCode
{
    public const int CodeLength = 3;

    private const string InvalidMessage = "Currency is not a supported ISO 4217 code.";

    private static readonly FrozenSet<string> AllowedCodes = new[]
    {
        "AED", "AUD", "BHD", "CAD", "CHF", "CNY", "DKK", "EUR", "GBP", "HKD",
        "IDR", "INR", "JPY", "KRW", "KWD", "MYR", "NOK", "NZD", "PHP", "SAR",
        "SEK", "SGD", "THB", "TWD", "USD", "VND", "ZAR"
    }.ToFrozenSet(StringComparer.Ordinal);

    private CurrencyCode(string code) => Code = code;

    public string Code { get; }

    public static IReadOnlyCollection<string> SupportedCodes => AllowedCodes;

    public static bool IsSupported(string? input) => TryCreate(input, out _);

    public static bool TryCreate(string? input, out CurrencyCode? currency)
    {
        currency = null;

        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var normalized = input.Trim().ToUpperInvariant();
        if (normalized.Length != CodeLength || !AllowedCodes.Contains(normalized))
        {
            return false;
        }

        currency = new CurrencyCode(normalized);
        return true;
    }

    /// <exception cref="ArgumentException">The input is not a supported ISO 4217 code.</exception>
    public static CurrencyCode Create(string? input)
    {
        if (!TryCreate(input, out var currency))
        {
            throw new ArgumentException(InvalidMessage, nameof(input));
        }

        return currency!;
    }

    public override string ToString() => Code;
}
