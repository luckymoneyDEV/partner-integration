using System.ComponentModel.DataAnnotations;

namespace PartnerIntegrationBff.Api.Security;

/// <summary>The configured partner-id-to-shared-secret map for <see cref="ConfiguredPartnerSecretStore"/>.</summary>
public sealed record PartnerHmacOptions
{
    public const string SectionName = "PartnerHmac";

    [Required]
    public IReadOnlyDictionary<string, string> PartnerSecrets { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}
