using Microsoft.AspNetCore.Authentication;
using Microsoft.OpenApi.Models;
using PartnerIntegrationBff.Api.ErrorHandling;
using PartnerIntegrationBff.Api.PartnerVerificationMock;
using PartnerIntegrationBff.Api.Security;
using PartnerIntegrationBff.Application.Transactions;

namespace PartnerIntegrationBff.Api.Configuration;

/// <summary>Registers everything the API layer itself owns: authentication, Swagger, and this layer's options.</summary>
public static class ApiServiceCollectionExtensions
{
    private const string ApiTitle = "Partner Integration BFF";
    private const string ApiVersion = "v1";
    private const string HmacSecuritySchemeDescription =
        $"Partner HMAC signature. Send {HmacAuthenticationDefaults.PartnerIdHeaderName}, " +
        $"{HmacAuthenticationDefaults.TimestampHeaderName} and {HmacAuthenticationDefaults.SignatureHeaderName} headers.";

    public static IServiceCollection AddPartnerAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<HmacAuthenticationOptions>()
            .Bind(configuration.GetSection(HmacAuthenticationOptions.SectionName));

        services.AddOptions<PartnerHmacOptions>()
            .Bind(configuration.GetSection(PartnerHmacOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IPartnerSecretStore, ConfiguredPartnerSecretStore>();

        services
            .AddAuthentication(HmacAuthenticationDefaults.AuthenticationScheme)
            .AddScheme<HmacAuthenticationOptions, HmacAuthenticationHandler>(
                HmacAuthenticationDefaults.AuthenticationScheme,
                configureOptions: static _ => { });

        services.AddAuthorizationBuilder();

        return services;
    }

    public static IServiceCollection AddApiOptions(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<TransactionValidationOptions>()
            .Bind(configuration.GetSection(TransactionValidationOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<MockVerificationOptions>()
            .Bind(configuration.GetSection(MockVerificationOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }

    public static IServiceCollection AddGlobalExceptionHandling(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        return services;
    }

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(ApiVersion, new OpenApiInfo { Title = ApiTitle, Version = ApiVersion });

            var scheme = new OpenApiSecurityScheme
            {
                Name = HmacAuthenticationDefaults.SignatureHeaderName,
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Scheme = HmacAuthenticationDefaults.AuthenticationScheme,
                Description = HmacSecuritySchemeDescription
            };

            options.AddSecurityDefinition(HmacAuthenticationDefaults.AuthenticationScheme, scheme);
        });

        return services;
    }
}
