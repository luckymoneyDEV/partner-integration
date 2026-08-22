using Microsoft.Extensions.Options;

namespace PartnerIntegrationBff.UnitTests.TestSupport;

/// <summary>
/// Builds <see cref="IOptions{TOptions}"/> instances from a plain value, so tests can supply
/// options without spinning up the configuration binding pipeline.
/// </summary>
internal static class OptionsHelpers
{
    public static IOptions<TOptions> ToOptions<TOptions>(this TOptions value) where TOptions : class =>
        Microsoft.Extensions.Options.Options.Create(value);
}
