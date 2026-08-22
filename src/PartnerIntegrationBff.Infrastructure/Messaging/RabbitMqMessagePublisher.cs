using System.Net.Mime;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PartnerIntegrationBff.Application.Abstractions;
using PartnerIntegrationBff.Domain.Transactions;
using PartnerIntegrationBff.Infrastructure.Messaging.Contracts;
using PartnerIntegrationBff.Infrastructure.Resilience;
using PartnerIntegrationBff.Infrastructure.Serialization;
using Polly;
using Polly.Registry;
using RabbitMQ.Client;

namespace PartnerIntegrationBff.Infrastructure.Messaging;

/// <summary>Publishes accepted transactions to RabbitMQ and waits for the broker to confirm them.</summary>
/// <remarks>
/// Publisher confirms are enabled and awaited: without them, a publish call returns as soon as
/// the bytes hit the socket, so the API could answer 202 for a message the broker never stored.
/// </remarks>
public sealed class RabbitMqMessagePublisher : IMessagePublisher
{
    private const string MessageTypeName = nameof(TransactionMessage);
    private const string SchemaVersionHeader = "x-schema-version";

    private static readonly CreateChannelOptions ConfirmingChannelOptions = new(
        publisherConfirmationsEnabled: true,
        publisherConfirmationTrackingEnabled: true);

    private readonly IRabbitMqConnectionProvider _connectionProvider;
    private readonly RabbitMqOptions _options;
    private readonly ResiliencePipeline _publishPipeline;
    private readonly ILogger<RabbitMqMessagePublisher> _logger;

    public RabbitMqMessagePublisher(
        IRabbitMqConnectionProvider connectionProvider,
        IOptions<RabbitMqOptions> options,
        ResiliencePipelineProvider<string> pipelineProvider,
        ILogger<RabbitMqMessagePublisher> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(pipelineProvider);

        _connectionProvider = connectionProvider;
        _options = options.Value;
        _publishPipeline = pipelineProvider.GetPipeline(ResiliencePipelineKeys.MessagePublish);
        _logger = logger;
    }

    public async Task<bool> PublishAsync(PartnerTransaction transaction, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var message = TransactionMessage.FromSnapshot(transaction.ToSnapshot());
        var body = JsonSerializer.SerializeToUtf8Bytes(message, JsonDefaults.Web);

        try
        {
            await _publishPipeline.ExecuteAsync(
                async (state, attemptToken) => await PublishOnceAsync(state.Body, state.Message, attemptToken),
                (Body: body, Message: message),
                cancellationToken);

            _logger.LogInformation(
                "Broker confirmed transaction {TransactionId} on exchange {Exchange}.",
                message.TransactionId,
                _options.ExchangeName);

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            BrokerTransientFailure.IsBrokerFailure(exception)
            || exception is ExecutionRejectedException or OperationCanceledException)
        {
            _logger.LogError(
                exception,
                "Broker did not confirm transaction {TransactionId}; the publish retry budget is spent.",
                message.TransactionId);

            return false;
        }
    }

    private async ValueTask PublishOnceAsync(
        ReadOnlyMemory<byte> body,
        TransactionMessage message,
        CancellationToken cancellationToken)
    {
        var connection = await _connectionProvider.GetConnectionAsync(cancellationToken);

        // Channels are cheap and not thread-safe, so one per publish rather than pooling.
        await using var channel = await connection.CreateChannelAsync(ConfirmingChannelOptions, cancellationToken);

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = MediaTypeNames.Application.Json,
            Type = MessageTypeName,
            MessageId = message.TransactionId,
            CorrelationId = message.TransactionReference,
            AppId = _options.ClientProvidedName,
            Timestamp = new AmqpTimestamp(message.AcceptedAt.ToUnixTimeSeconds()),
            Headers = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                [SchemaVersionHeader] = message.SchemaVersion
            }
        };

        // mandatory: true so an unroutable message raises an exception instead of vanishing.
        await channel.BasicPublishAsync(
            exchange: _options.ExchangeName,
            routingKey: _options.RoutingKey,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }
}
