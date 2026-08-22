using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PartnerIntegrationBff.Api.Contracts;
using PartnerIntegrationBff.IntegrationTests.TestSupport;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.IntegrationTests.Transactions;

/// <summary>
/// Full HTTP round-trips against the real, hosted application and a real RabbitMQ broker: the
/// only thing not real is the socket the partner verification call travels over (see
/// <see cref="PartnerBffWebApplicationFactory"/> for why).
/// </summary>
[Collection(RabbitMqCollection.Name)]
public sealed class TransactionsEndpointTests(RabbitMqContainerFixture rabbitMq) : IAsyncLifetime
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

    private static string ValidBody(string reference) => JsonSerializer.Serialize(new
    {
        partnerId = PartnerId,
        transactionReference = reference,
        amount = 250.00m,
        currency = "USD",
        timestamp = DateTimeOffset.UtcNow
    });

    [Fact]
    public async Task Submit_WithAValidSignedRequest_Returns202AndPublishesToTheBroker()
    {
        var reference = $"TXN-{Guid.NewGuid():N}";
        var request = SignedRequestBuilder.BuildSignedPost(TransactionsPath, PartnerId, Secret, ValidBody(reference));

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var body = await response.Content.ReadFromJsonAsync<SubmitTransactionResponse>();
        body.ShouldNotBeNull();
        body!.Status.ShouldBe("Queued");

        var message = await RabbitMqTestConsumer.ConsumeOneAsync<JsonElement>(
            rabbitMq.HostName, rabbitMq.Port, _factory.QueueName, TimeSpan.FromSeconds(10));

        message.ValueKind.ShouldNotBe(JsonValueKind.Undefined);
        message.GetProperty("transactionReference").GetString().ShouldBe(reference);
        message.GetProperty("transactionId").GetString().ShouldBe(body.TransactionId);
        message.GetProperty("status").GetString().ShouldBe("Queued");
    }

    [Fact]
    public async Task Submit_WithADuplicateReference_ReturnsTheOriginalResultAndDoesNotPublishASecondMessage()
    {
        var reference = $"TXN-{Guid.NewGuid():N}";
        var body = ValidBody(reference);

        var first = await _client.SendAsync(SignedRequestBuilder.BuildSignedPost(TransactionsPath, PartnerId, Secret, body));
        first.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var firstResult = await first.Content.ReadFromJsonAsync<SubmitTransactionResponse>();

        // Drain the first message so the queue only contains what the second call adds, if any.
        await RabbitMqTestConsumer.ConsumeOneAsync<JsonElement>(
            rabbitMq.HostName, rabbitMq.Port, _factory.QueueName, TimeSpan.FromSeconds(10));

        var second = await _client.SendAsync(SignedRequestBuilder.BuildSignedPost(TransactionsPath, PartnerId, Secret, body));

        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        var secondResult = await second.Content.ReadFromJsonAsync<SubmitTransactionResponse>();
        secondResult!.TransactionId.ShouldBe(firstResult!.TransactionId);

        var messageCount = await RabbitMqTestConsumer.GetMessageCountAsync(rabbitMq.HostName, rabbitMq.Port, _factory.QueueName);
        messageCount.ShouldBe(0u);
    }

    [Fact]
    public async Task Submit_WithANonPositiveAmount_Returns422WithFieldLevelErrors()
    {
        var invalidBody = JsonSerializer.Serialize(new
        {
            partnerId = PartnerId,
            transactionReference = $"TXN-{Guid.NewGuid():N}",
            amount = -5m,
            currency = "USD",
            timestamp = DateTimeOffset.UtcNow
        });

        var response = await _client.SendAsync(
            SignedRequestBuilder.BuildSignedPost(TransactionsPath, PartnerId, Secret, invalidBody));

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("errors").GetProperty("Amount").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Submit_ForAPartnerRejectedByVerification_Returns409()
    {
        const string rejectedPartnerId = "P-BLOCKED";
        var body = JsonSerializer.Serialize(new
        {
            partnerId = rejectedPartnerId,
            transactionReference = $"TXN-{Guid.NewGuid():N}",
            amount = 10m,
            currency = "USD",
            timestamp = DateTimeOffset.UtcNow
        });

        // Signed as the calling partner (P-1001) — the HMAC identity and the business
        // partnerId in the payload are deliberately independent concepts (see the security
        // handler's remarks), so this proves the mock's rejection list drives the 409, not auth.
        var response = await _client.SendAsync(SignedRequestBuilder.BuildSignedPost(TransactionsPath, PartnerId, Secret, body));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}
