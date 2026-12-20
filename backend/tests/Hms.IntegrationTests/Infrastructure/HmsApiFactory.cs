using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Hms.IntegrationTests.Infrastructure;

/// <summary>
/// Starts the real API in memory (same Program.cs, same middleware, same DI)
/// pointed at the given database.
/// </summary>
public sealed class HmsApiFactory(string connectionString, bool applyMigrations = true)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" keeps Development-only settings and endpoints out of the tests.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Hms", connectionString);
        builder.UseSetting("Database:ApplyMigrationsOnStartup", applyMigrations ? "true" : "false");
    }
}
