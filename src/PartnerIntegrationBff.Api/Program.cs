using PartnerIntegrationBff.Api.Configuration;
using PartnerIntegrationBff.Application.DependencyInjection;
using PartnerIntegrationBff.Infrastructure.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

// Each layer owns and registers its own services. Program.cs is a composition root, not a
// dumping ground: it says *that* every layer is wired up, not *how*.
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

builder.Services.AddApiOptions(builder.Configuration);
builder.Services.AddPartnerAuthentication(builder.Configuration);
builder.Services.AddGlobalExceptionHandling();

builder.Services.AddControllers();
builder.Services.AddApiDocumentation();
builder.Services.AddHealthChecks();

var app = builder.Build();

// The exception handler must be the first middleware in the pipeline so it can catch faults
// raised by anything after it, including authentication and model binding.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks(HealthCheckRoutes.Liveness).AllowAnonymous();

app.Run();

namespace PartnerIntegrationBff.Api
{
    /// <summary>Marker type exposing the entry point assembly to <c>WebApplicationFactory&lt;Program&gt;</c>.</summary>
    public sealed partial class Program;
}
