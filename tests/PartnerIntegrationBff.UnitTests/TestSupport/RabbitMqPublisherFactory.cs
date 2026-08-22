using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PartnerIntegrationBff.Application.Abstractions;
using PartnerIntegrationBff.Infrastructure.DependencyInjection;
using PartnerIntegrationBff.Infrastructure.Messaging;
using RabbitMQ.Client;

namespace PartnerIntegrationBff.UnitTests.TestSupport;

/// <summary>
/// Builds a real <see cref="IMessagePublisher"/> through the same
/// <c>AddInfrastructureServices</c> registration production uses, with the broker connection
/// swapped for a substitute — so these tests exercise the actual publish-resilience pipeline
/// wiring, not a hand-rolled copy of it.
/// </summary>
public static class RabbitMqPublisherFactory
{
    public static (IMessagePublisher Publisher, IChannel Channel, ServiceProvider Provider) Create(
        int maxRetryAttempts = 2)
    {
        var settings = new Dictionary<string, string?>
        {
            ["PartnerVerification:BaseAddress"] = "http://partner-verification.test/",
            ["Resilience:PartnerVerification:MaxRetryAttempts"] = "3",
            ["Resilience:MessagePublish:MaxRetryAttempts"] = maxRetryAttempts.ToString(),
            ["Resilience:MessagePublish:BaseDelay"] = "00:00:00.001",
            ["Resilience:MessagePublish:PerAttemptTimeout"] = "00:00:05",
            ["RabbitMq:HostName"] = "localhost"
        };

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var services = new ServiceCollection();
        services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddInfrastructureServices(configuration);

        var channel = Substitute.For<IChannel>();
        var connection = Substitute.For<IConnection>();
        connection
            .CreateChannelAsync(Arg.Any<CreateChannelOptions>(), Arg.Any<CancellationToken>())
            .Returns(channel);

        var connectionProvider = Substitute.For<IRabbitMqConnectionProvider>();
        connectionProvider
            .GetConnectionAsync(Arg.Any<CancellationToken>())
            .Returns(connection);

        // Replace, not TryAdd: AddInfrastructureServices already registered the real provider,
        // and this substitute needs to be the one actually resolved.
        services.Replace(ServiceDescriptor.Singleton(connectionProvider));

        var provider = services.BuildServiceProvider();
        var publisher = provider.GetRequiredService<IMessagePublisher>();

        return (publisher, channel, provider);
    }
}
