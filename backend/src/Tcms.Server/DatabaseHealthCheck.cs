using System.Data.Common;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Tcms.Server;

/// <summary>
/// <c>SELECT 1</c> over the <c>tcms_app</c> pool, so <c>/actuator/health</c> and its readiness group answer
/// <c>DOWN</c> when the application cannot reach its database as the role it runs as. No company context: it reads
/// no table.
/// </summary>
public sealed class DatabaseHealthCheck(DbDataSource dataSource) : IHealthCheck
{
    public const string Name = "database";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT 1");
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (DbException exception)
        {
            return HealthCheckResult.Unhealthy("The database did not answer SELECT 1 as the application role.", exception);
        }
    }
}
