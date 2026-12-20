namespace Hms.Infrastructure.Persistence;

/// <summary>Database settings, bound from the <c>Database</c> configuration section.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Name of the connection string under <c>ConnectionStrings</c>.</summary>
    public const string ConnectionStringName = "Hms";

    /// <summary>
    /// When true, pending EF Core migrations are applied as the API starts.
    /// Convenient for local development and Docker Compose. Hosted environments
    /// should leave it off and run migrations as a separate deployment step,
    /// so several API instances never race to change the schema.
    /// </summary>
    public bool ApplyMigrationsOnStartup { get; set; }
}
