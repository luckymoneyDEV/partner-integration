using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace PartnerIntegrationBff.Infrastructure.Messaging;

/// <summary>Opens the broker connection on first use and keeps it for the process lifetime.</summary>
public sealed class RabbitMqConnectionProvider(
    IOptions<RabbitMqOptions> options,
    IRabbitMqTopologyDeclarer topologyDeclarer,
    ILogger<RabbitMqConnectionProvider> logger) : IRabbitMqConnectionProvider
{
    private readonly RabbitMqOptions _options = options.Value;
    private readonly SemaphoreSlim _connectionGate = new(initialCount: 1, maxCount: 1);

    private IConnection? _connection;
    private bool _disposed;

    public async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_connection is { IsOpen: true } openConnection)
        {
            return openConnection;
        }

        await _connectionGate.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true } stillOpen)
            {
                return stillOpen;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            _connection = await CreateConnectionAsync(cancellationToken);
            await topologyDeclarer.DeclareAsync(_connection, cancellationToken);

            return _connection;
        }
        finally
        {
            _connectionGate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }

        _connectionGate.Dispose();
    }

    private async Task<IConnection> CreateConnectionAsync(CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.HostName,
            Port = _options.Port,
            UserName = _options.UserName,
            Password = _options.Password,
            VirtualHost = _options.VirtualHost,
            ClientProvidedName = _options.ClientProvidedName,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true
        };

        var connection = await factory.CreateConnectionAsync(cancellationToken);

        logger.LogInformation(
            "Opened broker connection {ClientProvidedName} to {HostName}:{Port}{VirtualHost}.",
            _options.ClientProvidedName,
            _options.HostName,
            _options.Port,
            _options.VirtualHost);

        return connection;
    }
}
