using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Infrastructure.Auditing;
using Hms.Infrastructure.Identity;
using Hms.Infrastructure.Persistence;
using Hms.Infrastructure.Security;
using Hms.Infrastructure.Tenancy;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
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
        services
            .AddOptions<PlatformOwnerOptions>()
            .Bind(configuration.GetSection(PlatformOwnerOptions.SectionName));

        services.AddMemoryCache();
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<TenantConnectionInterceptor>();
        services.AddScoped<AuditContext>();
        services.AddScoped<AuditSaveChangesInterceptor>();

        // Read lazily so tests (and hosting) can supply the connection string after startup code runs.
        services.AddDbContext<HmsDbContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>()
                .GetConnectionString(DatabaseOptions.ConnectionStringName);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"Connection string 'ConnectionStrings:{DatabaseOptions.ConnectionStringName}' is not set.");
            }

            ConfigureDbContext(options, connectionString);
            options.AddInterceptors(
                sp.GetRequiredService<TenantConnectionInterceptor>(),
                sp.GetRequiredService<AuditSaveChangesInterceptor>());
        });
        services.AddScoped<IHmsDbContext>(sp => sp.GetRequiredService<HmsDbContext>());
        services.AddScoped<IHospitalDirectory, HospitalDirectory>();

        // Identity: password hashing, lockout and user storage. The cookie itself is set up in the API.
        services
            .AddIdentityCore<ApplicationUser>(identity =>
            {
                // Length plus a block list (CommonPasswordValidator), not composition rules.
                identity.Password.RequiredLength = 8;
                identity.Password.RequireDigit = false;
                identity.Password.RequireLowercase = false;
                identity.Password.RequireUppercase = false;
                identity.Password.RequireNonAlphanumeric = false;
                identity.Password.RequiredUniqueChars = 3;
                identity.Lockout.AllowedForNewUsers = true;
                identity.Lockout.MaxFailedAccessAttempts = 5;
                identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                // User names are "{hospital}:{+phone}", built by code, never typed by people.
                identity.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyz0123456789:+";
                identity.User.RequireUniqueEmail = false;
            })
            .AddSignInManager()
            .AddEntityFrameworkStores<HmsDbContext>()
            .AddDefaultTokenProviders()
            .AddPasswordValidator<CommonPasswordValidator>();
        services.AddScoped<SessionService>();
        services.AddScoped<ISessionService>(sp => sp.GetRequiredService<SessionService>());
        services.AddScoped<ISessionRevoker>(sp => sp.GetRequiredService<SessionService>());
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IHospitalCounters, HospitalCounters>();
        services.AddSingleton<INationalIdProtector, NationalIdProtector>();
        services.AddSingleton<ITemporaryPasswordGenerator, TemporaryPasswordGenerator>();
        services.AddScoped<IPasswordResetNotifier, Notifications.OutboxPasswordResetNotifier>();

        // Messages: the outbox dispatcher and one sender per channel (adapters chosen by configuration).
        services.AddOptions<Notifications.NotificationOptions>().Bind(configuration.GetSection(Notifications.NotificationOptions.Section));
        var notifications = configuration.GetSection(Notifications.NotificationOptions.Section).Get<Notifications.NotificationOptions>() ?? new();
        if (string.Equals(notifications.Email.Provider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<Notifications.IMessageSender, Notifications.SmtpEmailSender>();
        }
        else
        {
            services.AddSingleton<Notifications.IMessageSender>(sp => ActivatorUtilities.CreateInstance<Notifications.LogMessageSender>(sp, Domain.Notifications.MessageChannel.Email));
        }

        services.AddSingleton<Notifications.IMessageSender>(sp => ActivatorUtilities.CreateInstance<Notifications.LogMessageSender>(sp, Domain.Notifications.MessageChannel.Sms));
        services.AddSingleton<Notifications.INotificationDispatcher, Notifications.NotificationDispatcher>();

        // Keys that encrypt the session cookie live in the database, so sessions survive
        // restarts and work across several API instances.
        services.AddDataProtection()
            .SetApplicationName("HMS")
            .PersistKeysToDbContext<HmsDbContext>();

        services
            .AddHealthChecks()
            // Runs a trivial query; fails if PostgreSQL cannot be reached.
            .AddDbContextCheck<HmsDbContext>("database", tags: [ReadinessTag]);

        // Order matters: migrations first, then the seeders that need the schema.
        services.AddHostedService<DatabaseMigrationHostedService>();
        services.AddHostedService<PlatformOwnerSeeder>();
        services.AddHostedService<Notifications.NotificationDispatcherHostedService>();

        return services;
    }

    internal static void ConfigureDbContext(DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            // C# PascalCase names become PostgreSQL snake_case (AppointmentStatus -> appointment_status),
            // so the database reads naturally in SQL and matches the plan's table names.
            .UseSnakeCaseNamingConvention();
}
