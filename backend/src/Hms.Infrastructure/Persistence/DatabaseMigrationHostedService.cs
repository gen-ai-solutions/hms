using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
/// If a migration fails, startup fails, which is what we want.
/// </remarks>
internal sealed partial class DatabaseMigrationHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<DatabaseOptions> options,
    ILogger<DatabaseMigrationHostedService> logger) : IHostedLifecycleService
{
    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.ApplyMigrationsOnStartup)
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HmsDbContext>();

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
