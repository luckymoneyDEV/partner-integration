namespace PartnerIntegrationBff.Domain.Transactions;

/// <summary>The identifier of the third-party partner submitting a transaction.</summary>
/// <remarks>
/// A reference type, not a <c>readonly record struct</c>: a struct's <c>default</c> would bypass
/// the constructor and produce an instance whose <see cref="Value"/> is <c>null</c> despite the
/// type claiming to always be valid. The only way to obtain one is <see cref="TryCreate"/> or
/// <see cref="Create"/>.
/// </remarks>
public sealed record PartnerId
{
    public const int MaxLength = 64;

    private const string EmptyMessage = "Partner id must be a non-empty value.";
    private const string TooLongMessage = "Partner id exceeds the maximum accepted length.";

    private PartnerId(string value) => Value = value;

    public string Value { get; }

    /// <summary>Use for untrusted input — returns <c>false</c> instead of throwing.</summary>
    public static bool TryCreate(string? input, out PartnerId? partnerId)
    {
        partnerId = null;

        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var normalized = input.Trim();
        if (normalized.Length > MaxLength)
        {
            return false;
        }

        partnerId = new PartnerId(normalized);
        return true;
    }

    /// <summary>Use only after validation has already passed — a throw here signals a bug.</summary>
    /// <exception cref="ArgumentException">The input was empty, whitespace, or too long.</exception>
    public static PartnerId Create(string? input)
    {
        if (!TryCreate(input, out var partnerId))
        {
            throw new ArgumentException(
                string.IsNullOrWhiteSpace(input) ? EmptyMessage : TooLongMessage,
                nameof(input));
        }

        return partnerId!;
    }

    public override string ToString() => Value;
}
