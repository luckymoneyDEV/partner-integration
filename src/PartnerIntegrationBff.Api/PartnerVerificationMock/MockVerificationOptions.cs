using System.ComponentModel.DataAnnotations;

namespace PartnerIntegrationBff.Api.PartnerVerificationMock;

/// <summary>Tunables for the in-solution mock partner verification API.</summary>
public sealed record MockVerificationOptions
{
    public const string SectionName = "PartnerVerificationMock";

    /// <summary>Probability, in [0, 1], that a call throws a simulated timeout. The brief specifies 0.3.</summary>
    [Range(0.0d, 1.0d)]
    public double SimulatedTimeoutProbability { get; init; } = 0.3d;

    /// <summary>Partner ids this mock treats as unknown — makes the 409 path deterministically reachable.</summary>
    public IReadOnlyCollection<string> RejectedPartnerIds { get; init; } = [];
}
