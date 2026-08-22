using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PartnerIntegrationBff.Application.Abstractions;
using ApiProgram = PartnerIntegrationBff.Api.Program;

namespace PartnerIntegrationBff.IntegrationTests.TestSupport;

/// <summary>
/// Hosts the real application in-process for HTTP round-trip tests, pointed at the shared
/// RabbitMQ container and with the partner verification client rerouted back into the same
/// <c>TestServer</c> instead of a real socket.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the verification client needs rerouting.</b> <c>HttpPartnerVerificationClient</c> is a
/// real <c>IHttpClientFactory</c> typed client that calls the mock verification endpoint over
/// genuine HTTP semantics — that is deliberate (see the plan). <c>WebApplicationFactory</c>,
/// however, serves requests through an in-memory <c>TestServer</c> with no open socket for that
/// call to land on. The fix is the same trick used for any service that calls itself: after the
/// host is built, its own <see cref="Microsoft.AspNetCore.TestHost.TestServer"/> can hand out an
/// in-memory <see cref="HttpMessageHandler"/> via <c>Server.CreateHandler()</c>, which is
/// installed as the verification client's primary handler. The request still traverses real
/// ASP.NET Core routing, model binding and the mock controller — only the socket is skipped.
/// </para>
/// <para>
/// <b>Why the queue/exchange names are randomised per factory instance.</b> All tests in the
/// collection share one broker container (starting one per test would dominate the run time).
/// Giving each test its own topology names is what keeps their assertions independent without
/// needing to serialise the tests against each other.
/// </para>
/// </remarks>
public sealed class PartnerBffWebApplicationFactory(RabbitMqContainerFixture rabbitMq) : WebApplicationFactory<ApiProgram>
{
    private static readonly IReadOnlyDictionary<string, string> DefaultPartnerSecrets =
        new Dictionary<string, string> { ["P-1001"] = "integration-test-shared-secret" };

    /// <summary>Unique per test instance, so tests never observe each other's messages.</summary>
    public string QueueName { get; } = $"test.partner.transactions.queue.{Guid.NewGuid():N}";

    /// <summary>Unique per test instance, so tests never observe each other's messages.</summary>
    public string ExchangeName { get; } = $"test.partner.transactions.exchange.{Guid.NewGuid():N}";

    /// <summary>Fixed: only meaningful in combination with the unique exchange/queue above.</summary>
    public string RoutingKey { get; } = "test.partner.transaction.received";

    /// <summary>
    /// Overridable before the first request. Left at 0 by default so most tests get a
    /// deterministic "always verified" mock — tests of the failure path raise it explicitly.
    /// </summary>
    public double SimulatedTimeoutProbability { get; set; }

    /// <summary>Overridable before the first request, to keep failure-path tests fast.</summary>
    public int PartnerVerificationMaxRetryAttempts { get; set; } = 3;

    /// <summary>Partner id to shared secret used for signing requests in these tests.</summary>
    public IReadOnlyDictionary<string, string> PartnerSecrets { get; init; } = DefaultPartnerSecrets;

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            var overrides = new Dictionary<string, string?>
            {
                ["RabbitMq:HostName"] = rabbitMq.HostName,
                ["RabbitMq:Port"] = rabbitMq.Port.ToString(CultureInfo.InvariantCulture),
                ["RabbitMq:QueueName"] = QueueName,
                ["RabbitMq:ExchangeName"] = ExchangeName,
                ["RabbitMq:RoutingKey"] = RoutingKey,

                ["PartnerVerification:BaseAddress"] = "http://partner-verification.test-server/",
                ["PartnerVerificationMock:SimulatedTimeoutProbability"] =
                    SimulatedTimeoutProbability.ToString(CultureInfo.InvariantCulture),

                ["Resilience:PartnerVerification:MaxRetryAttempts"] =
                    PartnerVerificationMaxRetryAttempts.ToString(CultureInfo.InvariantCulture),
                ["Resilience:PartnerVerification:BaseDelay"] = "00:00:00.010",
                ["Resilience:PartnerVerification:PerAttemptTimeout"] = "00:00:05",
                ["Resilience:PartnerVerification:TotalRequestTimeout"] = "00:00:20"
            };

            foreach (var (partnerId, secret) in PartnerSecrets)
            {
                overrides[$"PartnerHmac:PartnerSecrets:{partnerId}"] = secret;
            }

            configuration.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(services =>
        {
            // See the class remarks: reroutes the verification client back into this same
            // TestServer instead of attempting a real socket connection.
            services
                .AddHttpClient(typeof(IPartnerVerificationClient).Name)
                .ConfigurePrimaryHttpMessageHandler(() => Server.CreateHandler());
        });
    }
}
