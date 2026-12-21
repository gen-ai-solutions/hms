using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Hms.IntegrationTests.Infrastructure;

/// <summary>
/// Starts the real API in memory (same Program.cs, same middleware, same DI)
/// pointed at the given database.
/// </summary>
public sealed class HmsApiFactory(
    string appConnectionString,
    string? migrationsConnectionString,
    bool applyMigrations = true,
    Action<IServiceCollection>? configureServices = null) : WebApplicationFactory<Program>
{
    public const string PlatformOwnerPhone = "03000000000";
    public const string PlatformOwnerPassword = "platform-tests-2026";

    /// <summary>Password reset codes "sent" during the tests.</summary>
    public CapturedResetCodes ResetCodes { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" keeps Development-only settings and endpoints out of the tests.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Hms", appConnectionString);
        if (migrationsConnectionString is not null)
        {
            builder.UseSetting("ConnectionStrings:HmsMigrations", migrationsConnectionString);
        }

        builder.UseSetting("Database:ApplyMigrationsOnStartup", applyMigrations ? "true" : "false");
        if (applyMigrations)
        {
            // Seeding needs the database; a factory pointed at a dead database skips it.
            builder.UseSetting("Platform:Owner:Phone", PlatformOwnerPhone);
            builder.UseSetting("Platform:Owner:Password", PlatformOwnerPassword);
            builder.UseSetting("Platform:Owner:MustChangePassword", "false");
        }
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<Hms.Application.Abstractions.IPasswordResetNotifier>(ResetCodes);
            configureServices?.Invoke(services);
        });
    }
}
