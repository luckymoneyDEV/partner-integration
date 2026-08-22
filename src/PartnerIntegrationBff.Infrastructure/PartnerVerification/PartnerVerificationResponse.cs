namespace PartnerIntegrationBff.Infrastructure.PartnerVerification;

/// <summary>The body returned by the partner verification API — shared by the client and the mock.</summary>
public sealed record PartnerVerificationResponse(string PartnerId, bool Verified, string? Reason);
