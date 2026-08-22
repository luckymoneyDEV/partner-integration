using Microsoft.Extensions.Time.Testing;
using PartnerIntegrationBff.Application.Transactions;
using PartnerIntegrationBff.Domain.Transactions;
using PartnerIntegrationBff.UnitTests.TestSupport;
using Shouldly;
using Xunit;

namespace PartnerIntegrationBff.UnitTests.Application.Transactions;

public sealed class SubmitTransactionCommandValidatorTests
{
    private static readonly DateTimeOffset Now = new(2024, 5, 10, 14, 30, 0, TimeSpan.Zero);

    private readonly SubmitTransactionCommandValidator _validator;

    public SubmitTransactionCommandValidatorTests()
    {
        var timeProvider = new FakeTimeProvider(Now);
        var options = new TransactionValidationOptions
        {
            MaxClockSkew = TimeSpan.FromMinutes(5),
            MaxTransactionAge = TimeSpan.FromDays(7)
        };

        _validator = new SubmitTransactionCommandValidator(options.ToOptions(), timeProvider);
    }

    private static SubmitTransactionCommand ValidCommand() => new(
        "P-1001", "TXN-99823", 250.00m, "USD", Now);

    [Fact]
    public void Validate_WithAllValidFields_Passes()
    {
        var result = _validator.Validate(ValidCommand());

        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    [InlineData(-1000)]
    public void Validate_WithNonPositiveAmount_Fails(decimal amount)
    {
        var command = ValidCommand() with { Amount = amount };

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SubmitTransactionCommand.Amount));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithMissingPartnerId_Fails(string? partnerId)
    {
        var command = ValidCommand() with { PartnerId = partnerId };

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SubmitTransactionCommand.PartnerId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_WithMissingTransactionReference_Fails(string? reference)
    {
        var command = ValidCommand() with { TransactionReference = reference };

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SubmitTransactionCommand.TransactionReference));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ZZZ")]
    [InlineData("US")]
    public void Validate_WithInvalidCurrency_Fails(string? currency)
    {
        var command = ValidCommand() with { Currency = currency };

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SubmitTransactionCommand.Currency));
    }

    [Fact]
    public void Validate_WithMissingTimestamp_Fails()
    {
        var command = ValidCommand() with { Timestamp = default };

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SubmitTransactionCommand.Timestamp));
    }

    [Fact]
    public void Validate_WithTimestampBeyondClockSkew_Fails()
    {
        var command = ValidCommand() with { Timestamp = Now.AddMinutes(10) };

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SubmitTransactionCommand.Timestamp));
    }

    [Fact]
    public void Validate_WithinClockSkew_Passes()
    {
        var command = ValidCommand() with { Timestamp = Now.AddMinutes(4) };

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validate_WithTimestampOlderThanMaxAge_Fails()
    {
        var command = ValidCommand() with { Timestamp = Now.AddDays(-8) };

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SubmitTransactionCommand.Timestamp));
    }

    [Fact]
    public void Validate_WithMultipleInvalidFields_ReportsAllOfThem()
    {
        var command = new SubmitTransactionCommand(null, null, -1, "ZZZ", default);

        var result = _validator.Validate(command);

        result.IsValid.ShouldBeFalse();

        // Distinct: a missing default timestamp fails both the "required" and the "not too old"
        // rules, and the point of this test is that every invalid *field* is represented, not
        // that each field contributes exactly one error.
        result.Errors.Select(e => e.PropertyName).Distinct().ShouldBe(
            new[]
            {
                nameof(SubmitTransactionCommand.PartnerId),
                nameof(SubmitTransactionCommand.TransactionReference),
                nameof(SubmitTransactionCommand.Amount),
                nameof(SubmitTransactionCommand.Currency),
                nameof(SubmitTransactionCommand.Timestamp)
            },
            ignoreOrder: true);
    }
}
