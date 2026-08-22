namespace PartnerIntegrationBff.Infrastructure.PartnerVerification;

/// <summary>A credential ready to be written into an <c>Authorization</c> header.</summary>
public sealed record PartnerVerificationCredential(string Scheme, string Parameter);
