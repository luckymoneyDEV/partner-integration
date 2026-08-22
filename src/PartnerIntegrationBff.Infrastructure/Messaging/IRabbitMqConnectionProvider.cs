using RabbitMQ.Client;

namespace PartnerIntegrationBff.Infrastructure.Messaging;

/// <summary>Hands out a single, long-lived, topology-ready broker connection.</summary>
public interface IRabbitMqConnectionProvider : IAsyncDisposable
{
    /// <summary>Opens the connection and declares the topology on first use.</summary>
    Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken);
}
