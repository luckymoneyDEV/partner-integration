using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PartnerIntegrationBff.Application.Abstractions;
using PartnerIntegrationBff.Infrastructure.DependencyInjection;

namespace PartnerIntegrationBff.UnitTests.TestSupport;

/// <summary>
/// Builds a real <see cref="IPartnerVerificationClient"/> through the exact DI registration
/// <c>InfrastructureServiceCollectionExtensions.AddInfrastructureServices</c> uses in production,
/// with only the wire transport swapped for a <see cref="ScriptedDelegatingHandler"/>.
/// </summary>
/// <remarks>
/// This is deliberately not a reimplementation of the resilience pipeline against a raw
/// <see cref="Polly.ResiliencePipeline"/> — that would test a second copy of the policy, not the
/// one actually registered. Going through <c>AddInfrastructureServices</c> means these tests
/// fail the instant the production wiring drifts from what they assert.
/// </remarks>
public static class PartnerVerificationClientFactory
{
    public static (IPartnerVerificationClient Client, ScriptedDelegatingHandler Handler, ServiceProvider Provider) Create(
        int maxRetryAttempts = 3,
        int circuitBreakerMinimumThroughput = 4,
        double circuitBreakerFailureRatio = 0.5,
        TimeSpan? circuitBreakerBreakDuration = null,
        TimeSpan? circuitBreakerSamplingDuration = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["PartnerVerification:BaseAddress"] = "http://partner-verification.test/",
            ["Resilience:PartnerVerification:MaxRetryAttempts"] = maxRetryAttempts.ToString(),
            ["Resilience:PartnerVerification:BaseDelay"] = "00:00:00.001",
            ["Resilience:PartnerVerification:PerAttemptTimeout"] = "00:00:05",
            ["Resilience:PartnerVerification:TotalRequestTimeout"] = "00:00:30",
            ["Resilience:PartnerVerification:CircuitBreakerFailureRatio"] = circuitBreakerFailureRatio.ToString("F2"),
            ["Resilience:PartnerVerification:CircuitBreakerSamplingDuration"] =
                (circuitBreakerSamplingDuration ?? TimeSpan.FromSeconds(30)).ToString(),
            ["Resilience:PartnerVerification:CircuitBreakerMinimumThroughput"] = circuitBreakerMinimumThroughput.ToString(),
            ["Resilience:PartnerVerification:CircuitBreakerBreakDuration"] =
                (circuitBreakerBreakDuration ?? TimeSpan.FromSeconds(30)).ToString(),
            ["Resilience:MessagePublish:MaxRetryAttempts"] = "2",
            ["Resilience:MessagePublish:BaseDelay"] = "00:00:00.001",
            ["Resilience:MessagePublish:PerAttemptTimeout"] = "00:00:05",
            ["RabbitMq:HostName"] = "localhost"
        };

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var services = new ServiceCollection();
        services.AddSingleton<Microsoft.Extensions.Logging.ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddInfrastructureServices(configuration);

        var handler = new ScriptedDelegatingHandler();

        // Swaps only the wire transport. Everything else — base address, the authentication
        // handler, the resilience pipeline — is exactly what production resolves.
        //
        // The name matters: AddHttpClient<TClient, TImplementation>() registers under
        // TypeNameHelper.GetTypeDisplayName(typeof(TClient), fullName: false) — the type's SHORT
        // name, not its namespace-qualified FullName. Registering under the wrong name silently
        // creates an unrelated named client that never intercepts the typed client's requests.
        services
            .AddHttpClient(typeof(IPartnerVerificationClient).Name)
            .ConfigurePrimaryHttpMessageHandler(() => handler);

        var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IPartnerVerificationClient>();

        return (client, handler, provider);
    }
}
