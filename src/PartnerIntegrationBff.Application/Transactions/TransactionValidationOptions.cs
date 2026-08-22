using System.ComponentModel.DataAnnotations;

namespace PartnerIntegrationBff.Application.Transactions;

/// <summary>Tunable bounds for transaction validation, bound from configuration.</summary>
public sealed record TransactionValidationOptions
{
    public const string SectionName = "TransactionValidation";

    /// <summary>How far into the future a partner timestamp may sit before it is rejected.</summary>
    [Required]
    public TimeSpan MaxClockSkew { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>How old a partner timestamp may be before it is rejected.</summary>
    [Required]
    public TimeSpan MaxTransactionAge { get; init; } = TimeSpan.FromDays(7);
}
