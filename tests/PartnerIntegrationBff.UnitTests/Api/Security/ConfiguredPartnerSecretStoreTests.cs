using Microsoft.Extensions.Options;
using NSubstitute;
using PartnerIntegrationBff.Api.Security;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Api.Security;

public sealed class ConfiguredPartnerSecretStoreTests
{
    [Fact]
    public async Task TryGetSecretAsync_ForAKnownPartner_ReturnsItsSecret()
    {
        var monitor = Substitute.For<IOptionsMonitor<PartnerHmacOptions>>();
        monitor.CurrentValue.Returns(new PartnerHmacOptions
        {
            PartnerSecrets = new Dictionary<string, string> { ["P-1001"] = "top-secret" }
        });
        var store = new ConfiguredPartnerSecretStore(monitor);

        var secret = await store.TryGetSecretAsync("P-1001", CancellationToken.None);

        secret.ShouldBe("top-secret");
    }

    [Fact]
    public async Task TryGetSecretAsync_ForAnUnknownPartner_ReturnsNull()
    {
        var monitor = Substitute.For<IOptionsMonitor<PartnerHmacOptions>>();
        monitor.CurrentValue.Returns(new PartnerHmacOptions());
        var store = new ConfiguredPartnerSecretStore(monitor);

        var secret = await store.TryGetSecretAsync("P-unknown", CancellationToken.None);

        secret.ShouldBeNull();
    }
}
