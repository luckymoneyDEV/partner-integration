using RabbitMQ.Client;

namespace PartnerIntegrationBff.Infrastructure.Messaging;

/// <summary>Declares the exchange, queue and binding this service publishes into.</summary>
public interface IRabbitMqTopologyDeclarer
{
    /// <summary>Idempotent: safe to call on every reconnect.</summary>
    Task DeclareAsync(IConnection connection, CancellationToken cancellationToken);
}
