using Hms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hms.IntegrationTests.Infrastructure;

[Collection(PostgresTestGroup.Name)]
public sealed class MigrationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Startup_applies_every_migration()
    {
        await using var factory = new HmsApiFactory(postgres.ConnectionString);
        _ = factory.CreateClient(); // starts the host, which runs the migrations

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HmsDbContext>();

        var pending = await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken);
        var applied = await db.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);

        Assert.Empty(pending);
        Assert.Contains(applied, m => m.EndsWith("_InitialCreate", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Model_has_no_changes_missing_from_migrations()
    {
        // Fails when someone changes an entity but forgets `dotnet ef migrations add`.
        await using var factory = new HmsApiFactory(postgres.ConnectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HmsDbContext>();

        Assert.False(db.Database.HasPendingModelChanges());
    }
}
