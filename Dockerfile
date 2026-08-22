# syntax=docker/dockerfile:1

# Multi-stage build: the SDK image (large, has compilers) only exists in the build stage;
# the runtime image (small, ASP.NET Core runtime only) is what actually ships.

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Central Package Management and analyzer-severity files copied first, alongside just the
# .csproj files, so Docker's layer cache is invalidated by a dependency change but not by every
# source edit. .editorconfig matters here, not just for IDE style: it is what pins several
# analyzer severities (see its CA1848 entry), and omitting it would let a newer SDK's analyzer
# defaults fail this build in ways `dotnet build` never showed locally.
COPY Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/PartnerIntegrationBff.Domain/PartnerIntegrationBff.Domain.csproj src/PartnerIntegrationBff.Domain/
COPY src/PartnerIntegrationBff.Application/PartnerIntegrationBff.Application.csproj src/PartnerIntegrationBff.Application/
COPY src/PartnerIntegrationBff.Infrastructure/PartnerIntegrationBff.Infrastructure.csproj src/PartnerIntegrationBff.Infrastructure/
COPY src/PartnerIntegrationBff.Api/PartnerIntegrationBff.Api.csproj src/PartnerIntegrationBff.Api/
RUN dotnet restore src/PartnerIntegrationBff.Api/PartnerIntegrationBff.Api.csproj

COPY src/ src/
RUN dotnet publish src/PartnerIntegrationBff.Api/PartnerIntegrationBff.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# curl exists only to give the HEALTHCHECK below something to call; the aspnet base image does
# not include it. A few hundred KB is a reasonable trade for docker-compose being able to gate
# `depends_on: condition: service_healthy` on this container actually being ready.
RUN apt-get update \
    && apt-get install --no-install-recommends -y curl \
    && rm -rf /var/lib/apt/lists/*

# Runs as the SDK image's built-in non-root user rather than root — a container escape should
# not also hand the attacker root inside the container.
USER app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0

EXPOSE 8080

COPY --from=build /app/publish .

# /health is a liveness-only probe (see HealthCheckRoutes.cs) — it does not depend on RabbitMQ or
# the partner verification API, so a temporary downstream outage never flaps this container's
# health status; the resilience pipeline is what absorbs that, not a restart.
HEALTHCHECK --interval=10s --timeout=3s --start-period=15s --retries=5 \
    CMD ["curl", "--fail", "http://localhost:8080/health"]

ENTRYPOINT ["dotnet", "PartnerIntegrationBff.Api.dll"]
