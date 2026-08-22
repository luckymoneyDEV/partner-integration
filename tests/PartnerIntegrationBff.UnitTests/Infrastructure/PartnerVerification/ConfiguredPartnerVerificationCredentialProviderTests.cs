using Microsoft.Extensions.Options;
using NSubstitute;
using PartnerIntegrationBff.Infrastructure.PartnerVerification;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Infrastructure.PartnerVerification;

public sealed class ConfiguredPartnerVerificationCredentialProviderTests
{
    [Fact]
    public async Task GetCredentialAsync_WithAConfiguredApiKey_ReturnsACredential()
    {
        var monitor = Substitute.For<IOptionsMonitor<PartnerVerificationOptions>>();
        monitor.CurrentValue.Returns(new PartnerVerificationOptions
        {
            BaseAddress = new Uri("http://partner-verification.test/"),
            ApiKey = "key-123",
            AuthenticationScheme = "Bearer"
        });
        var provider = new ConfiguredPartnerVerificationCredentialProvider(monitor);

        var credential = await provider.GetCredentialAsync(CancellationToken.None);

        credential.ShouldNotBeNull();
        credential!.Scheme.ShouldBe("Bearer");
        credential.Parameter.ShouldBe("key-123");
    }

    [Fact]
    public async Task GetCredentialAsync_WithNoConfiguredApiKey_ReturnsNull()
    {
        var monitor = Substitute.For<IOptionsMonitor<PartnerVerificationOptions>>();
        monitor.CurrentValue.Returns(new PartnerVerificationOptions
        {
            BaseAddress = new Uri("http://partner-verification.test/"),
            ApiKey = null
        });
        var provider = new ConfiguredPartnerVerificationCredentialProvider(monitor);

        var credential = await provider.GetCredentialAsync(CancellationToken.None);

        credential.ShouldBeNull();
    }
}
