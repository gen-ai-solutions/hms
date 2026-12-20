using Testcontainers.PostgreSql;

namespace Hms.IntegrationTests.Infrastructure;

/// <summary>
/// One real PostgreSQL server in Docker, shared by every integration test in the run.
/// Using the real database (not an in-memory fake) means tests exercise the same SQL,
/// constraints and, from Stage 1, row-level security that production uses.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    // Same major version as docker-compose.yml, so tests match local runs.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("hms_tests")
        .WithUsername("hms")
        .WithPassword("hms_tests")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}

/// <summary>Groups tests that share <see cref="PostgresFixture"/>.</summary>
[CollectionDefinition(Name)]
public sealed class PostgresTestGroup : ICollectionFixture<PostgresFixture>
{
    public const string Name = "PostgreSQL";
}
