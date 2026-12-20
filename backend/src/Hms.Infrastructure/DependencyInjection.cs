using Hms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Hms.Infrastructure;

/// <summary>Registers the Infrastructure layer's services.</summary>
public static class DependencyInjection
{
    /// <summary>Tag on health checks that must pass before the API takes traffic.</summary>
    public const string ReadinessTag = "ready";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services
            .AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName));

        // Read lazily so tests (and hosting) can supply the connection string after startup code runs.
        services.AddDbContext<HmsDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>()
                .GetConnectionString(DatabaseOptions.ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Connection string 'ConnectionStrings:{DatabaseOptions.ConnectionStringName}' is not set.");

            options
                .UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsHistoryTable("__ef_migrations_history"))
                // C# PascalCase names become PostgreSQL snake_case (AppointmentStatus -> appointment_status),
                // so the database reads naturally in SQL and matches the plan's table names.
                .UseSnakeCaseNamingConvention();
        });

        services
            .AddHealthChecks()
            // Runs a trivial query; fails if PostgreSQL cannot be reached.
            .AddDbContextCheck<HmsDbContext>("database", tags: [ReadinessTag]);

        services.AddHostedService<DatabaseMigrationHostedService>();

        return services;
    }
}
