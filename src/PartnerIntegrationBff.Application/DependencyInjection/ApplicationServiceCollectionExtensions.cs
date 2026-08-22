using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PartnerIntegrationBff.Application.Transactions;

namespace PartnerIntegrationBff.Application.DependencyInjection;

/// <summary>Registers everything the Application layer owns.</summary>
public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);

        // Stateless once built, so a singleton rather than FluentValidation's default scoped lifetime.
        services.TryAddSingleton<IValidator<SubmitTransactionCommand>, SubmitTransactionCommandValidator>();

        services.TryAddScoped<ISubmitTransactionHandler, SubmitTransactionHandler>();

        return services;
    }
}
