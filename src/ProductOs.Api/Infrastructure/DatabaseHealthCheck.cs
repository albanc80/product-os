using Microsoft.Extensions.Diagnostics.HealthChecks;
using ProductOs.Infrastructure.Persistence;

namespace ProductOs.Api.Infrastructure;

/// <summary>Readiness probe (§10) — verifies the app can reach PostgreSQL.</summary>
public sealed class DatabaseHealthCheck(ProductOsDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(ct)
                ? HealthCheckResult.Healthy("Database reachable.")
                : HealthCheckResult.Unhealthy("Database unreachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database check failed.", ex);
        }
    }
}
