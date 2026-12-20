using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hms.Infrastructure.Persistence;

/// <summary>Applies EF Core migrations when <see cref="DatabaseOptions.ApplyMigrationsOnStartup"/> is on.</summary>
public static partial class DatabaseMigrationExtensions
{
    public static async Task ApplyMigrationsIfEnabledAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        if (!options.ApplyMigrationsOnStartup)
        {
            return;
        }

        var logger = scope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(DatabaseMigrationExtensions));
        var db = scope.ServiceProvider.GetRequiredService<HmsDbContext>();

        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        LogApplyingMigrations(logger, pending.Count);
        await db.Database.MigrateAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying {Count} pending database migration(s)")]
    private static partial void LogApplyingMigrations(ILogger logger, int count);
}
