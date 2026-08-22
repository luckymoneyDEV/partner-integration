using PartnerIntegrationBff.Domain.Transactions;

namespace PartnerIntegrationBff.Application.Abstractions;

/// <summary>Verifies that a partner is known to the platform before their transaction is accepted.</summary>
/// <remarks>
/// Implementations must not throw for transport failures — retries and circuit breaking are the
/// implementation's concern, and once exhausted the answer is
/// <see cref="PartnerVerificationResult.Unavailable"/>, not an exception.
/// </remarks>
public interface IPartnerVerificationClient
{
    Task<PartnerVerificationResult> VerifyAsync(PartnerId partnerId, CancellationToken cancellationToken);
}
