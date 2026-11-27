using housing_scheme_tracker_dal;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace housing_scheme_tracker_bal.Services;

/// <summary>
/// Readiness check: MongoDB answers <c>ping</c> (TSD §6.4).
/// </summary>
public sealed class DatabaseHealthCheck(Dal dal) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await dal.PingAsync(cancellationToken);
            return HealthCheckResult.Healthy("MongoDB is reachable.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy("MongoDB is not reachable.", exception);
        }
    }
}
