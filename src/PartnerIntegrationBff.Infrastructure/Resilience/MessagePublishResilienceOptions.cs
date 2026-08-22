using System.ComponentModel.DataAnnotations;

namespace PartnerIntegrationBff.Infrastructure.Resilience;

/// <summary>
/// Resilience settings for publishing to the broker. No circuit breaker: a broker outage should
/// be reported promptly, not hidden behind a fast-fail meant for a degraded partner API.
/// </summary>
public sealed record MessagePublishResilienceOptions
{
    public const string SectionName = "Resilience:MessagePublish";

    [Range(1, 5)]
    public int MaxRetryAttempts { get; init; } = 2;

    public TimeSpan BaseDelay { get; init; } = TimeSpan.FromMilliseconds(150);

    public TimeSpan PerAttemptTimeout { get; init; } = TimeSpan.FromSeconds(5);
}
