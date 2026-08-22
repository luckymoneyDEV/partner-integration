using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PartnerIntegrationBff.Application.Abstractions;
using PartnerIntegrationBff.Infrastructure.Idempotency;
using PartnerIntegrationBff.Infrastructure.Messaging;
using PartnerIntegrationBff.Infrastructure.PartnerVerification;
using PartnerIntegrationBff.Infrastructure.Resilience;
using Polly;
using Polly.Retry;
using Polly.Timeout;

namespace PartnerIntegrationBff.Infrastructure.DependencyInjection;

/// <summary>
/// Wires up the partner verification HTTP client, the broker publisher, the idempotency store,
/// and the resilience pipelines that guard them.
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.BindValidatedOptions<PartnerVerificationOptions>(configuration, PartnerVerificationOptions.SectionName);
        services.BindValidatedOptions<PartnerVerificationResilienceOptions>(configuration, PartnerVerificationResilienceOptions.SectionName);
        services.BindValidatedOptions<MessagePublishResilienceOptions>(configuration, MessagePublishResilienceOptions.SectionName);
        services.BindValidatedOptions<RabbitMqOptions>(configuration, RabbitMqOptions.SectionName);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();

        services.AddPartnerVerificationClient();
        services.AddRabbitMqPublisher();

        return services;
    }

    /// <summary><c>ValidateOnStart</c> fails the process at boot on a bad override, instead of degrading silently under load.</summary>
    private static void BindValidatedOptions<TOptions>(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName)
        where TOptions : class
    {
        services.AddOptions<TOptions>()
            .Bind(configuration.GetSection(sectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
    }

    /// <summary>
    /// Handler order matters: resilience wraps the auth handler, so authentication runs *inside*
    /// the retry loop and each attempt gets a fresh credential.
    /// </summary>
    private static void AddPartnerVerificationClient(this IServiceCollection services)
    {
        services.TryAddSingleton<IPartnerVerificationCredentialProvider, ConfiguredPartnerVerificationCredentialProvider>();
        services.TryAddTransient<PartnerVerificationAuthenticationHandler>();

        var httpClientBuilder = services
            .AddHttpClient<IPartnerVerificationClient, HttpPartnerVerificationClient>(ConfigureClient);

        httpClientBuilder.AddResilienceHandler(
            ResiliencePipelineKeys.PartnerVerification,
            ConfigurePartnerVerificationPipeline);

        httpClientBuilder.AddHttpMessageHandler<PartnerVerificationAuthenticationHandler>();
    }

    private static void ConfigureClient(IServiceProvider serviceProvider, HttpClient client)
    {
        var options = serviceProvider.GetRequiredService<IOptions<PartnerVerificationOptions>>().Value;

        client.BaseAddress = options.BaseAddress;
        client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);

        // The resilience pipeline owns timeouts, so HttpClient's own default must not fire first.
        client.Timeout = Timeout.InfiniteTimeSpan;
    }

    private static void ConfigurePartnerVerificationPipeline(
        ResiliencePipelineBuilder<HttpResponseMessage> builder,
        ResilienceHandlerContext context)
    {
        context.EnableReloads<PartnerVerificationResilienceOptions>();

        var options = context.ServiceProvider
            .GetRequiredService<IOptions<PartnerVerificationResilienceOptions>>().Value;

        var logger = context.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(ResiliencePipelineKeys.PartnerVerification);

        builder
            .AddTimeout(options.TotalRequestTimeout)
            .AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = options.MaxRetryAttempts,
                Delay = options.BaseDelay,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = arguments => ValueTask.FromResult(IsRetryableOutcome(arguments.Outcome)),
                OnRetry = arguments =>
                {
                    logger.LogWarning(
                        "Retrying partner verification (attempt {AttemptNumber}) after {Delay}. Reason: {Reason}",
                        arguments.AttemptNumber + 1,
                        arguments.RetryDelay,
                        DescribeOutcome(arguments.Outcome));

                    return default;
                }
            })
            .AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
            {
                FailureRatio = options.CircuitBreakerFailureRatio,
                SamplingDuration = options.CircuitBreakerSamplingDuration,
                MinimumThroughput = options.CircuitBreakerMinimumThroughput,
                BreakDuration = options.CircuitBreakerBreakDuration,
                ShouldHandle = arguments => ValueTask.FromResult(IsRetryableOutcome(arguments.Outcome)),
                OnOpened = arguments =>
                {
                    logger.LogError(
                        "Partner verification circuit opened for {BreakDuration}; requests will fast-fail until it closes.",
                        arguments.BreakDuration);

                    return default;
                },
                OnClosed = _ =>
                {
                    logger.LogInformation("Partner verification circuit closed; traffic resumed.");
                    return default;
                }
            })
            .AddTimeout(options.PerAttemptTimeout);
    }

    /// <summary>Shared by retry and breaker so both agree on what counts as a failure. A definitive 404 is not retried.</summary>
    private static bool IsRetryableOutcome(Outcome<HttpResponseMessage> outcome) => outcome.Exception switch
    {
        HttpRequestException => true,
        TimeoutRejectedException => true,
        TimeoutException => true,
        null => TransientHttpFailure.IsTransient(outcome.Result),
        _ => false
    };

    private static string DescribeOutcome(Outcome<HttpResponseMessage> outcome) =>
        outcome.Exception?.GetType().Name
        ?? outcome.Result?.StatusCode.ToString()
        ?? string.Empty;

    private static void AddRabbitMqPublisher(this IServiceCollection services)
    {
        services.TryAddSingleton<IRabbitMqTopologyDeclarer, RabbitMqTopologyDeclarer>();
        services.TryAddSingleton<IRabbitMqConnectionProvider, RabbitMqConnectionProvider>();
        services.TryAddSingleton<IMessagePublisher, RabbitMqMessagePublisher>();

        services.AddResiliencePipeline(ResiliencePipelineKeys.MessagePublish, (builder, context) =>
        {
            var options = context.ServiceProvider
                .GetRequiredService<IOptions<MessagePublishResilienceOptions>>().Value;

            var logger = context.ServiceProvider
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger(ResiliencePipelineKeys.MessagePublish);

            builder
                .AddRetry(new RetryStrategyOptions
                {
                    MaxRetryAttempts = options.MaxRetryAttempts,
                    Delay = options.BaseDelay,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    ShouldHandle = new PredicateBuilder().Handle<Exception>(BrokerTransientFailure.IsTransient),
                    OnRetry = arguments =>
                    {
                        logger.LogWarning(
                            arguments.Outcome.Exception,
                            "Retrying broker publish (attempt {AttemptNumber}) after {Delay}.",
                            arguments.AttemptNumber + 1,
                            arguments.RetryDelay);

                        return default;
                    }
                })
                .AddTimeout(options.PerAttemptTimeout);
        });
    }
}
