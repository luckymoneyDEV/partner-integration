using System.Net;

namespace PartnerIntegrationBff.UnitTests.TestSupport;

/// <summary>
/// A fake transport handler that plays back a scripted sequence of outcomes, one per request.
/// </summary>
/// <remarks>
/// This is the fake the resilience tests inject in place of the real socket handler, per the
/// plan's testing strategy: the pipeline's retry/circuit-breaker *behaviour* is asserted
/// deterministically against a scripted handler, never against the mock endpoint's real 30%
/// randomness, which would make the tests flaky by construction.
/// </remarks>
public sealed class ScriptedDelegatingHandler : DelegatingHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _script = new();

    public int RequestCount { get; private set; }

    /// <summary>Queues the next call to throw the given exception.</summary>
    public ScriptedDelegatingHandler ThenThrow(Exception exception)
    {
        _script.Enqueue(() => throw exception);
        return this;
    }

    /// <summary>Queues the next call to return the given status code.</summary>
    public ScriptedDelegatingHandler ThenReturn(HttpStatusCode statusCode)
    {
        _script.Enqueue(() => new HttpResponseMessage(statusCode));
        return this;
    }

    /// <summary>Queues the next call to return a 200 OK with a "verified" body.</summary>
    public ScriptedDelegatingHandler ThenReturnVerified()
    {
        _script.Enqueue(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"partnerId":"P-1001","verified":true,"reason":null}""")
        });
        return this;
    }

    /// <summary>Every call beyond the scripted ones repeats this outcome.</summary>
    public Func<HttpResponseMessage>? Fallback { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestCount++;

        var next = _script.Count > 0
            ? _script.Dequeue()
            : Fallback ?? throw new InvalidOperationException("ScriptedDelegatingHandler ran out of scripted responses.");

        return Task.FromResult(next());
    }
}
