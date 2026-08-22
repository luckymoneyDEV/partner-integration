namespace PartnerIntegrationBff.Domain.Transactions;

/// <summary>The partner's own reference for a transaction — also the idempotency key.</summary>
public sealed record TransactionReference
{
    public const int MaxLength = 128;

    private const string EmptyMessage = "Transaction reference must be a non-empty value.";
    private const string TooLongMessage = "Transaction reference exceeds the maximum accepted length.";

    private TransactionReference(string value) => Value = value;

    public string Value { get; }

    public static bool TryCreate(string? input, out TransactionReference? reference)
    {
        reference = null;

        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var normalized = input.Trim();
        if (normalized.Length > MaxLength)
        {
            return false;
        }

        reference = new TransactionReference(normalized);
        return true;
    }

    /// <exception cref="ArgumentException">The input was empty, whitespace, or too long.</exception>
    public static TransactionReference Create(string? input)
    {
        if (!TryCreate(input, out var reference))
        {
            throw new ArgumentException(
                string.IsNullOrWhiteSpace(input) ? EmptyMessage : TooLongMessage,
                nameof(input));
        }

        return reference!;
    }

    public override string ToString() => Value;
}
