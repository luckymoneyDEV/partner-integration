using System.Net;
using PartnerIntegrationBff.Application.Abstractions;
using PartnerIntegrationBff.Domain.Transactions;
using PartnerIntegrationBff.UnitTests.TestSupport;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Infrastructure.Resilience;

/// <summary>
/// Exercises the exact resilience pipeline <c>AddInfrastructureServices</c> registers for the
/// partner verification client, against a scripted fake transport — this is the "core of the
/// exercise" coverage the plan calls for: retry-then-succeed, retry-then-exhaust, and
/// circuit-open, asserted deterministically rather than against the mock endpoint's real
/// randomness.
/// </summary>
public sealed class PartnerVerificationResilienceTests
{
    private static readonly PartnerId Partner = PartnerId.Create("P-1001");

    [Fact]
    public async Task VerifyAsync_WhenTransportFailsFewerTimesThanRetryBudget_SucceedsAfterRetrying()
    {
        var (client, handler, provider) = PartnerVerificationClientFactory.Create(maxRetryAttempts: 3);
        await using var _ = provider;

        handler
            .ThenThrow(new HttpRequestException("simulated timeout"))
            .ThenThrow(new HttpRequestException("simulated timeout"))
            .ThenReturnVerified();

        var result = await client.VerifyAsync(Partner, CancellationToken.None);

        result.ShouldBeOfType<PartnerVerificationResult.Verified>();
        handler.RequestCount.ShouldBe(3);
    }

    [Fact]
    public async Task VerifyAsync_WhenTransportFailsMoreTimesThanRetryBudget_ReturnsUnavailableAfterExhaustingRetries()
    {
        var (client, handler, provider) = PartnerVerificationClientFactory.Create(
            maxRetryAttempts: 2,
            // High enough that this scenario's handful of calls never trips the breaker —
            // this test is isolating the retry budget, not the breaker.
            circuitBreakerMinimumThroughput: 1000);
        await using var _ = provider;

        handler.Fallback = () => throw new HttpRequestException("simulated timeout");

        var result = await client.VerifyAsync(Partner, CancellationToken.None);

        result.ShouldBeOfType<PartnerVerificationResult.Unavailable>();

        // First attempt + 2 configured retries = 3 total attempts, then the budget is spent.
        handler.RequestCount.ShouldBe(3);
    }

    [Fact]
    public async Task VerifyAsync_WhenAPartnerIsUnknown_ReturnsRejectedWithoutRetrying()
    {
        var (client, handler, provider) = PartnerVerificationClientFactory.Create(maxRetryAttempts: 3);
        await using var _ = provider;

        handler.ThenReturn(HttpStatusCode.NotFound);

        var result = await client.VerifyAsync(Partner, CancellationToken.None);

        result.ShouldBeOfType<PartnerVerificationResult.Rejected>();

        // A definitive "no" is not a transient failure: retrying it would only add latency for
        // an answer that was never going to change.
        handler.RequestCount.ShouldBe(1);
    }

    [Fact]
    public async Task VerifyAsync_AfterEnoughFailuresToTripTheBreaker_FastFailsWithoutCallingTheTransport()
    {
        var (client, handler, provider) = PartnerVerificationClientFactory.Create(
            // The minimum Polly's HttpRetryStrategyOptions allows; the breaker assertion below
            // does not depend on the retry count, only on enough failing calls to trip it.
            maxRetryAttempts: 1,
            circuitBreakerMinimumThroughput: 2,
            circuitBreakerFailureRatio: 0.5,
            circuitBreakerBreakDuration: TimeSpan.FromMinutes(5),
            circuitBreakerSamplingDuration: TimeSpan.FromMinutes(5));
        await using var _ = provider;

        handler.Fallback = () => throw new HttpRequestException("simulated outage");

        // Two failing calls at 100% failure ratio, at the configured minimum throughput of 2,
        // is enough to trip the breaker.
        await client.VerifyAsync(Partner, CancellationToken.None);
        await client.VerifyAsync(Partner, CancellationToken.None);

        var requestCountAfterTripping = handler.RequestCount;

        var resultAfterOpen = await client.VerifyAsync(Partner, CancellationToken.None);

        resultAfterOpen.ShouldBeOfType<PartnerVerificationResult.Unavailable>();

        // The open circuit rejects the call before it ever reaches the transport.
        handler.RequestCount.ShouldBe(requestCountAfterTripping);
    }
}
