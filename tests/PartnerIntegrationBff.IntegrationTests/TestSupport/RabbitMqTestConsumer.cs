using System.Text;
using System.Text.Json;
using PartnerIntegrationBff.Infrastructure.Serialization;
using RabbitMQ.Client;

namespace PartnerIntegrationBff.IntegrationTests.TestSupport;

/// <summary>
/// Consumes a single message back off a queue for assertion, using a connection independent of
/// the application under test.
/// </summary>
/// <remarks>
/// Deliberately a separate connection from the app's own <c>IRabbitMqConnectionProvider</c>: an
/// end-to-end test should prove the message is durably on the broker for anyone to read, not
/// just that the app's in-process view of it looks right.
/// </remarks>
public static class RabbitMqTestConsumer
{
    /// <summary>Waits up to <paramref name="timeout"/> for one message and deserializes its body.</summary>
    /// <returns>The deserialized body, or <c>null</c> if no message arrived within the timeout.</returns>
    public static async Task<TMessage?> ConsumeOneAsync<TMessage>(
        string hostName,
        int port,
        string queueName,
        TimeSpan timeout)
    {
        var factory = new ConnectionFactory { HostName = hostName, Port = port };

        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        using var cts = new CancellationTokenSource(timeout);

        while (!cts.IsCancellationRequested)
        {
            var result = await channel.BasicGetAsync(queueName, autoAck: true, cts.Token);
            if (result is not null)
            {
                var json = Encoding.UTF8.GetString(result.Body.Span);
                return JsonSerializer.Deserialize<TMessage>(json, JsonDefaults.Web);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), CancellationToken.None);
        }

        return default;
    }

    /// <summary>Returns the number of messages currently ready on the queue.</summary>
    public static async Task<uint> GetMessageCountAsync(string hostName, int port, string queueName)
    {
        var factory = new ConnectionFactory { HostName = hostName, Port = port };

        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        var declareOk = await channel.QueueDeclarePassiveAsync(queueName);
        return declareOk.MessageCount;
    }
}
