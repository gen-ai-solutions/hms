using Npgsql;
using Testcontainers.PostgreSql;

namespace Hms.IntegrationTests.Infrastructure;

/// <summary>
/// A real PostgreSQL server in Docker, set up like production: migrations run as the
/// owner, and the app connects as <c>hms_app</c>, a role without superuser rights, so
/// row-level security really applies in tests (superusers bypass it).
/// </summary>
public sealed class PostgresDatabase : IAsyncDisposable
{
    public const string AppRole = "hms_app";
    public const string AppPassword = "hms_app_tests";

    // Same major version as docker-compose.yml, so tests match local runs.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("hms_tests")
        .WithUsername("hms")
        .WithPassword("hms_tests")
        .Build();

    /// <summary>Schema owner (superuser). Used for migrations and test setup only.</summary>
    public string OwnerConnectionString => _container.GetConnectionString();

    /// <summary>What the API uses.</summary>
    public string AppConnectionString => new NpgsqlConnectionStringBuilder(OwnerConnectionString)
    {
        Username = AppRole,
        Password = AppPassword,
    }.ConnectionString;

    public async Task StartAsync()
    {
        await _container.StartAsync();
        // Mirrors ops/postgres/init/10-app-role.sh.
        await using var connection = new NpgsqlConnection(OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            CREATE ROLE {AppRole} LOGIN PASSWORD '{AppPassword}' NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS;
            GRANT USAGE ON SCHEMA public TO {AppRole};
            ALTER DEFAULT PRIVILEGES FOR ROLE hms IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO {AppRole};
            ALTER DEFAULT PRIVILEGES FOR ROLE hms IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO {AppRole};
            """;
        await command.ExecuteNonQueryAsync();
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
