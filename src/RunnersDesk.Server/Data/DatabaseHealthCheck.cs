using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace RunnersDesk.Server.Data;

/// <summary>Tells the platform whether the server can reach its database (ADR 0039).</summary>
/// <param name="db">The database of the running server.</param>
public sealed class DatabaseHealthCheck(RunnersDeskDbContext db) : IHealthCheck
{
    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The database cannot be reached.");
}
