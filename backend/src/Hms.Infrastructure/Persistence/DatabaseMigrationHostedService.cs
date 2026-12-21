using Hms.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hms.Infrastructure.Persistence;

/// <summary>
/// Applies pending EF Core migrations while the host is starting, when
/// <see cref="DatabaseOptions.ApplyMigrationsOnStartup"/> is on.
/// </summary>
/// <remarks>
/// It runs in <see cref="IHostedLifecycleService.StartingAsync"/>, which the host calls
/// before any other hosted service starts, including the web server. So the API never
/// accepts a request against an out-of-date schema. Doing this in a hosted service rather
/// than in Program.cs also means the in-memory test host runs it exactly like the real one.
/// It uses the <c>HmsMigrations</c> connection (the schema owner) when configured, because
/// the app's own role should not be allowed to change the schema.
/// If a migration fails, startup fails, which is what we want.
/// </remarks>
internal sealed partial class DatabaseMigrationHostedService(
    IConfiguration configuration,
    IOptions<DatabaseOptions> options,
    ILogger<DatabaseMigrationHostedService> logger) : IHostedLifecycleService
{
    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.ApplyMigrationsOnStartup)
        {
            return;
        }

        var connectionString = configuration.GetConnectionString(DatabaseOptions.MigrationsConnectionStringName)
            ?? configuration.GetConnectionString(DatabaseOptions.ConnectionStringName)
            ?? throw new InvalidOperationException("No connection string for migrations.");

        var builder = new DbContextOptionsBuilder<HmsDbContext>();
        DependencyInjection.ConfigureDbContext(builder, connectionString);

        var tenant = new TenantContext();
        tenant.UseSystem();
        await using var db = new HmsDbContext(builder.Options, tenant);

        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Count();
        LogApplyingMigrations(logger, pending);
        await db.Database.MigrateAsync(cancellationToken);
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying {Count} pending database migration(s)")]
    private static partial void LogApplyingMigrations(ILogger logger, int count);
}
