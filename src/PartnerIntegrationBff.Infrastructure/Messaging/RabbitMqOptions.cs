using System.ComponentModel.DataAnnotations;

namespace PartnerIntegrationBff.Infrastructure.Messaging;

/// <summary>Broker connection details and the topology this service publishes into.</summary>
public sealed record RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    [Required]
    public string HostName { get; init; } = "localhost";

    [Range(1, 65535)]
    public int Port { get; init; } = 5672;

    [Required]
    public string UserName { get; init; } = "guest";

    [Required]
    public string Password { get; init; } = "guest";

    [Required]
    public string VirtualHost { get; init; } = "/";

    /// <summary>Shown in the RabbitMQ management UI, for triage.</summary>
    [Required]
    public string ClientProvidedName { get; init; } = "partner-integration-bff";

    [Required]
    public string ExchangeName { get; init; } = "partner.transactions.exchange";

    [Required]
    public string QueueName { get; init; } = "partner.transactions.queue";

    [Required]
    public string RoutingKey { get; init; } = "partner.transaction.received";
}
