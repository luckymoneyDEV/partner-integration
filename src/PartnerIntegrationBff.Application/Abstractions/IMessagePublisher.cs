using PartnerIntegrationBff.Domain.Transactions;

namespace PartnerIntegrationBff.Application.Abstractions;

/// <summary>Hands an accepted transaction to the message broker.</summary>
public interface IMessagePublisher
{
    /// <returns>
    /// <c>true</c> once the broker has confirmed the message is stored; <c>false</c> if it could
    /// not be confirmed after retries. Transport faults are reported as a value, not thrown.
    /// </returns>
    Task<bool> PublishAsync(PartnerTransaction transaction, CancellationToken cancellationToken);
}
