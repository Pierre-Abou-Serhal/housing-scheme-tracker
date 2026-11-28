using housing_scheme_tracker_dal.Migrations;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace housing_scheme_tracker_dal.Indexes;

/// <summary>
/// Creates indexes and runs migrations when the API starts, before it accepts requests (TSD §4.3, §4.6).
/// If MongoDB cannot be reached, start-up fails and Docker restarts the container.
/// </summary>
public sealed class DatabaseInitializer(
    IndexInitializer indexes,
    MigrationRunner migrations,
    ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await indexes.CreateAsync(cancellationToken);
        await migrations.RunAsync(cancellationToken);
        logger.LogInformation("Database indexes and migrations are up to date");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
