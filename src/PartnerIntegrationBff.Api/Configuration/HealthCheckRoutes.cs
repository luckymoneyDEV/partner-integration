namespace PartnerIntegrationBff.Api.Configuration;

public static class HealthCheckRoutes
{
    /// <summary>
    /// Liveness only — does not check RabbitMQ or the partner verification API, since a
    /// temporary downstream outage is exactly what the resilience pipeline exists to absorb,
    /// not a reason to restart the process.
    /// </summary>
    public const string Liveness = "/health";
}
