using System.ComponentModel.DataAnnotations;

namespace PartnerIntegrationBff.Infrastructure.PartnerVerification;

/// <summary>Where the partner verification API lives and how to authenticate to it.</summary>
public sealed record PartnerVerificationOptions
{
    public const string SectionName = "PartnerVerification";

    [Required]
    public required Uri BaseAddress { get; init; }

    /// <summary><c>null</c> when no auth is needed — the case for the in-solution mock.</summary>
    public string? ApiKey { get; init; }

    public string AuthenticationScheme { get; init; } = "Bearer";

    public string UserAgent { get; init; } = "PartnerIntegrationBff";
}
