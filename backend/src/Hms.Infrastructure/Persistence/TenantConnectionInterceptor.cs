using System.Data.Common;
using Hms.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Hms.Infrastructure.Persistence;

/// <summary>
/// Hospital isolation, second lock: tells PostgreSQL which hospital this connection works for.
/// </summary>
/// <remarks>
/// Every time EF Core opens a connection it runs
/// <c>set_config('app.scope', ...)</c> and <c>set_config('app.hospital_id', ...)</c>.
/// The row-level security policies on hospital-owned tables compare each row's
/// <c>hospital_id</c> with these settings, so even a hand-written SQL query that forgot its
/// <c>WHERE</c> clause cannot see another hospital's rows. The values are session-level;
/// Npgsql resets session state when a connection goes back to the pool, and the next open
/// sets them again. Parameters are used, never string concatenation.
/// </remarks>
internal sealed class TenantConnectionInterceptor(ITenantContext tenant) : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = CreateCommand(connection);
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var command = CreateCommand(connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand CreateCommand(DbConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.scope', @scope, false), set_config('app.hospital_id', @hospital, false)";
        Add(command, "scope", tenant.Scope.ToString().ToLowerInvariant());
        Add(command, "hospital", tenant.HospitalId?.ToString() ?? string.Empty);
        return command;
    }

    private static void Add(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
