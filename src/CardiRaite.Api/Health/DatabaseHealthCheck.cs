using CardiRaite.Api.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CardiRaite.Api.Health;

public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly CardiRaiteDbContext _db;

    public DatabaseHealthCheck(CardiRaiteDbContext db) => _db = db;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy("SQL disponible.")
                : HealthCheckResult.Unhealthy("SQL no está disponible.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("No se pudo comprobar SQL.", ex);
        }
    }
}
