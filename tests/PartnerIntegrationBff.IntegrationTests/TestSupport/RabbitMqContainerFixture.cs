using Testcontainers.RabbitMq;
using Xunit;

namespace PartnerIntegrationBff.IntegrationTests.TestSupport;

/// <summary>
/// Starts a single real RabbitMQ broker in a container, shared by every integration test in the
/// collection.
/// </summary>
/// <remarks>
/// One container for the whole test run, not one per test class: a broker takes real seconds to
/// start, and every test in this collection only needs a broker to exist, not one it doesn't
/// share with anyone else — each test uses its own uniquely-named queue/exchange (see
/// <see cref="PartnerBffWebApplicationFactory"/>), so sharing the broker creates no cross-test
/// coupling.
/// </remarks>
public sealed class RabbitMqContainerFixture : IAsyncLifetime
{
    // Testcontainers generates a random username/password by default; pinned to guest/guest so
    // the application's own default RabbitMqOptions credentials work against this container
    // without the test needing to thread generated credentials through configuration.
    private readonly RabbitMqContainer _container = new RabbitMqBuilder("rabbitmq:3.13-management")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();

    public string HostName => _container.Hostname;

    public int Port => _container.GetMappedPublicPort(5672);

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

/// <summary>Groups every test class that needs the shared <see cref="RabbitMqContainerFixture"/>.</summary>
[CollectionDefinition(Name)]
public sealed class RabbitMqCollection : ICollectionFixture<RabbitMqContainerFixture>
{
    public const string Name = "RabbitMQ collection";
}
