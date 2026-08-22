namespace PartnerIntegrationBff.Application.Abstractions;

/// <summary>The outcome of verifying a partner against the partner verification API.</summary>
public abstract record PartnerVerificationResult
{
    private PartnerVerificationResult()
    {
    }

    /// <summary>The partner is known and permitted to submit transactions.</summary>
    public sealed record Verified : PartnerVerificationResult
    {
        public static Verified Instance { get; } = new();
    }

    /// <summary>The verification API definitively rejected this partner.</summary>
    public sealed record Rejected(string Reason) : PartnerVerificationResult;

    /// <summary>The verification API could not be reached: retries exhausted or circuit open.</summary>
    public sealed record Unavailable : PartnerVerificationResult
    {
        public static Unavailable Instance { get; } = new();
    }
}
