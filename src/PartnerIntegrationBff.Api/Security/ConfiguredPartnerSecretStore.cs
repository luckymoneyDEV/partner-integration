using Microsoft.Extensions.Options;

namespace PartnerIntegrationBff.Api.Security;

/// <summary>Resolves partner secrets from the statically configured <see cref="PartnerHmacOptions"/> map.</summary>
public sealed class ConfiguredPartnerSecretStore(
    IOptionsMonitor<PartnerHmacOptions> optionsMonitor) : IPartnerSecretStore
{
    public ValueTask<string?> TryGetSecretAsync(string partnerId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var found = optionsMonitor.CurrentValue.PartnerSecrets.TryGetValue(partnerId, out var secret)
            ? secret
            : null;

        return ValueTask.FromResult(found);
    }
}
