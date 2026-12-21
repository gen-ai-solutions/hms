namespace Hms.Infrastructure.Persistence;

/// <summary>Database settings, bound from the <c>Database</c> configuration section.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Connection the app uses. Should be a role WITHOUT superuser rights, so
    /// PostgreSQL row-level security applies to it (superusers bypass it).</summary>
    public const string ConnectionStringName = "Hms";

    /// <summary>Optional connection used only to apply migrations (the schema owner).
    /// Falls back to <see cref="ConnectionStringName"/> when not set.</summary>
    public const string MigrationsConnectionStringName = "HmsMigrations";

    /// <summary>
    /// When true, pending EF Core migrations are applied as the API starts.
    /// Convenient for local development and Docker Compose. Hosted environments
    /// should leave it off and run migrations as a separate deployment step,
    /// so several API instances never race to change the schema.
    /// </summary>
    public bool ApplyMigrationsOnStartup { get; set; }
}
