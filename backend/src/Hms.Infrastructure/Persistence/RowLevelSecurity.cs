using Microsoft.EntityFrameworkCore.Migrations;

namespace Hms.Infrastructure.Persistence;

/// <summary>
/// Helpers that migrations use to switch on PostgreSQL row-level security for a
/// hospital-owned table. Every migration that creates such a table must call
/// <see cref="EnableHospitalIsolation"/>; a test checks no table was missed.
/// </summary>
public static class RowLevelSecurity
{
    /// <summary>Rows are visible and writable only for the hospital set on the connection,
    /// or in the trusted system scope.</summary>
    public const string HospitalCondition =
        "current_setting('app.scope', true) = 'system' " +
        "OR hospital_id = NULLIF(current_setting('app.hospital_id', true), '')::uuid";

    public static void EnableHospitalIsolation(this MigrationBuilder migrationBuilder, string table, bool allowPlatformRows = false)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        var condition = allowPlatformRows
            ? $"{HospitalCondition} OR (hospital_id IS NULL AND current_setting('app.scope', true) = 'platform')"
            : HospitalCondition;

        // FORCE applies the policy to the table owner too, not only to other roles.
        migrationBuilder.Sql($"ALTER TABLE {table} ENABLE ROW LEVEL SECURITY;");
        migrationBuilder.Sql($"ALTER TABLE {table} FORCE ROW LEVEL SECURITY;");
        migrationBuilder.Sql($"CREATE POLICY hospital_isolation ON {table} USING ({condition}) WITH CHECK ({condition});");
    }

    public static void DisableHospitalIsolation(this MigrationBuilder migrationBuilder, string table)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql($"DROP POLICY IF EXISTS hospital_isolation ON {table};");
        migrationBuilder.Sql($"ALTER TABLE {table} NO FORCE ROW LEVEL SECURITY;");
        migrationBuilder.Sql($"ALTER TABLE {table} DISABLE ROW LEVEL SECURITY;");
    }
}
