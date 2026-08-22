using System.ComponentModel.DataAnnotations;

namespace PartnerIntegrationBff.Infrastructure.Resilience;

/// <summary>Tunables for the partner verification resilience pipeline, bound from configuration.</summary>
public sealed record PartnerVerificationResilienceOptions
{
    public const string SectionName = "Resilience:PartnerVerification";

    /// <summary>Minimum is 1 — Polly's <c>HttpRetryStrategyOptions</c> requires at least one retry.</summary>
    [Range(1, 10)]
    public int MaxRetryAttempts { get; init; } = 3;

    public TimeSpan BaseDelay { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>Ceiling on a single attempt, so one hung call can't consume the whole retry budget.</summary>
    public TimeSpan PerAttemptTimeout { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Ceiling on the whole pipeline including retries and backoff.</summary>
    public TimeSpan TotalRequestTimeout { get; init; } = TimeSpan.FromSeconds(10);

    [Range(0.0d, 1.0d)]
    public double CircuitBreakerFailureRatio { get; init; } = 0.5d;

    public TimeSpan CircuitBreakerSamplingDuration { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Minimum calls in the window before the ratio can trip the breaker.</summary>
    [Range(2, 1000)]
    public int CircuitBreakerMinimumThroughput { get; init; } = 5;

    public TimeSpan CircuitBreakerBreakDuration { get; init; } = TimeSpan.FromSeconds(15);
}
