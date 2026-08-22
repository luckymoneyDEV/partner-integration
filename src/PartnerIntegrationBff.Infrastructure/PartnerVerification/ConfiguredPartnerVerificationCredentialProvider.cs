using Microsoft.Extensions.Options;

namespace PartnerIntegrationBff.Infrastructure.PartnerVerification;

/// <summary>Presents the statically configured API key, if one is configured.</summary>
public sealed class ConfiguredPartnerVerificationCredentialProvider(
    IOptionsMonitor<PartnerVerificationOptions> optionsMonitor) : IPartnerVerificationCredentialProvider
{
    public ValueTask<PartnerVerificationCredential?> GetCredentialAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var options = optionsMonitor.CurrentValue;

        var credential = string.IsNullOrWhiteSpace(options.ApiKey)
            ? null
            : new PartnerVerificationCredential(options.AuthenticationScheme, options.ApiKey);

        return ValueTask.FromResult(credential);
    }
}
