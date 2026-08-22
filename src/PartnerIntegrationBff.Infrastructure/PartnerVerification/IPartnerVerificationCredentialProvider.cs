namespace PartnerIntegrationBff.Infrastructure.PartnerVerification;

/// <summary>Supplies the credential to present to the partner verification API.</summary>
/// <remarks>
/// Separated from <see cref="PartnerVerificationAuthenticationHandler"/> so how a credential is
/// obtained (static config today, a caching OAuth2 flow tomorrow) can change independently of
/// how it's attached to a request.
/// </remarks>
public interface IPartnerVerificationCredentialProvider
{
    ValueTask<PartnerVerificationCredential?> GetCredentialAsync(CancellationToken cancellationToken);
}
