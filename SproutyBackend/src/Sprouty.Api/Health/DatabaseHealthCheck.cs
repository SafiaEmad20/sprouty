using Microsoft.Extensions.Diagnostics.HealthChecks;
using Sprouty.Infrastructure.Persistence;

namespace Sprouty.Api.Health
{
    // GET /health: 200 when the API is up AND the database is reachable, otherwise 503.
    // Useful before a demo: if this is red, run Update-Database / start LocalDB first.
    public class DatabaseHealthCheck : IHealthCheck
    {
        private readonly AppDbContext _context;

        public DatabaseHealthCheck(AppDbContext context)
        {
            _context = context;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var canConnect = await _context.Database.CanConnectAsync(cancellationToken);

                return canConnect
                    ? HealthCheckResult.Healthy("Database is reachable.")
                    : HealthCheckResult.Unhealthy("Database is not reachable.");
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy("Database check failed.", ex);
            }
        }
    }
}
