using System.Net;
using System.Text;
using System.Text.Json;
using PartnerIntegrationBff.Api.Security;
using PartnerIntegrationBff.IntegrationTests.TestSupport;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.IntegrationTests.Security;

/// <summary>
/// Proves <c>PartnerHmac</c> authentication actually gates the endpoint end to end, through the
/// real ASP.NET Core authentication pipeline rather than by calling the handler directly.
/// </summary>
[Collection(RabbitMqCollection.Name)]
public sealed class HmacAuthTests(RabbitMqContainerFixture rabbitMq) : IAsyncLifetime
{
    private const string TransactionsPath = "/api/v1/partner/transactions";
    private const string PartnerId = "P-1001";
    private const string Secret = "integration-test-shared-secret";

    private PartnerBffWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public Task InitializeAsync()
    {
        _factory = new PartnerBffWebApplicationFactory(rabbitMq);
        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static string ValidBody() => JsonSerializer.Serialize(new
    {
        partnerId = PartnerId,
        transactionReference = $"TXN-{Guid.NewGuid():N}",
        amount = 250.00m,
        currency = "USD",
        timestamp = DateTimeOffset.UtcNow
    });

    [Fact]
    public async Task Submit_WithAValidSignature_IsAuthenticated()
    {
        var request = SignedRequestBuilder.BuildSignedPost(TransactionsPath, PartnerId, Secret, ValidBody());

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Submit_WithNoAuthenticationHeaders_Returns401()
    {
        var response = await _client.PostAsync(
            TransactionsPath,
            new StringContent(ValidBody(), Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Submit_WithATamperedBody_Returns401()
    {
        var request = SignedRequestBuilder.BuildSignedPost(TransactionsPath, PartnerId, Secret, ValidBody());

        // Sign one body, send a different one — simulates a man-in-the-middle or a client bug
        // that mutates the payload after signing.
        request.Content = new StringContent(ValidBody(), Encoding.UTF8, "application/json");

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Submit_WithTheWrongSecret_Returns401()
    {
        var request = SignedRequestBuilder.BuildSignedPost(
            TransactionsPath, PartnerId, "not-the-configured-secret", ValidBody());

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Submit_ForAnUnregisteredPartnerId_Returns401()
    {
        var request = SignedRequestBuilder.BuildSignedPost(TransactionsPath, "P-UNKNOWN", Secret, ValidBody());

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Submit_WithAStaleTimestamp_Returns401()
    {
        var request = SignedRequestBuilder.BuildSignedPost(
            TransactionsPath, PartnerId, Secret, ValidBody(), timestamp: DateTimeOffset.UtcNow.AddHours(-1));

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
