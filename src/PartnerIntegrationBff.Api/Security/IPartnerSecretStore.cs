namespace PartnerIntegrationBff.Api.Security;

/// <summary>Resolves the shared signing secret registered for a given partner.</summary>
public interface IPartnerSecretStore
{
    /// <returns>The secret, or <c>null</c> if the partner is unknown.</returns>
    ValueTask<string?> TryGetSecretAsync(string partnerId, CancellationToken cancellationToken);
}
