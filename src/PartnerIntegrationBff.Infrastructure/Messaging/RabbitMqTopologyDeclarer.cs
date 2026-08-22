using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace PartnerIntegrationBff.Infrastructure.Messaging;

/// <summary>Declares a durable direct exchange, a durable queue, and the binding between them.</summary>
public sealed class RabbitMqTopologyDeclarer(
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqTopologyDeclarer> logger) : IRabbitMqTopologyDeclarer
{
    private readonly RabbitMqOptions _options = options.Value;

    public async Task DeclareAsync(IConnection connection, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);

        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: _options.ExchangeName,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: _options.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: _options.QueueName,
            exchange: _options.ExchangeName,
            routingKey: _options.RoutingKey,
            cancellationToken: cancellationToken);

        logger.LogInformation(
            "Declared exchange {Exchange} bound to queue {Queue} on routing key {RoutingKey}.",
            _options.ExchangeName,
            _options.QueueName,
            _options.RoutingKey);
    }
}
