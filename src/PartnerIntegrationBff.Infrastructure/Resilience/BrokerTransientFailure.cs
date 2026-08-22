using System.Net.Sockets;
using RabbitMQ.Client.Exceptions;

namespace PartnerIntegrationBff.Infrastructure.Resilience;

/// <summary>The single definition of which broker faults are worth retrying.</summary>
/// <remarks>
/// <see cref="BrokerUnreachableException"/> — "the broker is down" — derives from
/// <see cref="IOException"/>, not <see cref="RabbitMQClientException"/>; a predicate that only
/// handles the latter silently fails to retry the most common failure.
/// <see cref="PublishReturnException"/> (unroutable message) is deterministic and excluded —
/// retrying it just burns the budget to arrive at the same answer.
/// </remarks>
public static class BrokerTransientFailure
{
    public static bool IsTransient(Exception exception) => exception switch
    {
        PublishReturnException => false,
        RabbitMQClientException => true,
        IOException => true,
        SocketException => true,
        TimeoutException => true,
        _ => false
    };

    public static bool IsBrokerFailure(Exception exception) =>
        exception is PublishReturnException || IsTransient(exception);
}
