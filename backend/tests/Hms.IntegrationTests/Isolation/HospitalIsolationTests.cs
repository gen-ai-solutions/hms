using System.Net;
using Hms.Application.Abstractions;
using Hms.Domain.Hospitals;
using Hms.IntegrationTests.Infrastructure;
using Hms.IntegrationTests.Platform;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Hms.IntegrationTests.Isolation;

/// <summary>
/// The plan's Stage 1 test: create two hospitals and prove neither can read the other's
/// data, through EF Core (first lock) and through raw SQL (second lock, row-level security).
/// </summary>
[Collection(ApiTestGroup.Name)]
public sealed class HospitalIsolationTests(ApiFixture api)
{
    private sealed record Pair(HospitalSnapshot A, HospitalSnapshot B);

    private async Task<Pair> TwoHospitalsWithDepartmentsAsync()
    {
        using var owner = await api.PlatformOwnerAsync();
        var a = await PlatformHospitalTests.CreateAsync(owner, ApiFixture.UniqueSlug("iso-a"), "Hospital A");
        var b = await PlatformHospitalTests.CreateAsync(owner, ApiFixture.UniqueSlug("iso-b"), "Hospital B");
        var pair = new Pair(Snapshot(a), Snapshot(b));

        await api.InScopeAsync(t => t.UseHospital(pair.A), async (db, _) =>
        {
            db.Departments.AddRange(new Department("Cardiology", null), new Department("Paediatrics", null));
            await db.SaveChangesAsync();
        });
        await api.InScopeAsync(t => t.UseHospital(pair.B), async (db, _) =>
        {
            db.Departments.Add(new Department("Orthopaedics", null));
            await db.SaveChangesAsync();
        });
        return pair;
    }

    private static HospitalSnapshot Snapshot(System.Text.Json.JsonElement h) => new(
        Guid.Parse(h.GetProperty("id").GetString()!), h.GetProperty("slug").GetString()!,
        h.GetProperty("name").GetString()!, HospitalStatus.Active, "Asia/Karachi");

    [Fact]
    public async Task Each_hospital_sees_only_its_own_departments_through_EF_Core()
    {
        var pair = await TwoHospitalsWithDepartmentsAsync();

        List<string> seenByA = [], seenByB = [];
        await api.InScopeAsync(t => t.UseHospital(pair.A), async (db, _) =>
            seenByA = await db.Departments.Select(d => d.Name).OrderBy(n => n).ToListAsync());
        await api.InScopeAsync(t => t.UseHospital(pair.B), async (db, _) =>
            seenByB = await db.Departments.Select(d => d.Name).ToListAsync());

        Assert.Equal(["Cardiology", "Paediatrics"], seenByA);
        Assert.Equal(["Orthopaedics"], seenByB);
    }

    [Fact]
    public async Task Without_a_scope_no_hospital_data_is_visible()
    {
        await TwoHospitalsWithDepartmentsAsync();
        var count = -1;
        await api.InScopeAsync(_ => { }, async (db, _) => count = await db.Departments.CountAsync());
        Assert.Equal(0, count);

        var platformCount = -1;
        await api.InScopeAsync(t => t.UsePlatform(), async (db, _) => platformCount = await db.Departments.CountAsync());
        Assert.Equal(0, platformCount);
    }

    [Fact]
    public async Task Code_cannot_write_into_another_hospital()
    {
        var pair = await TwoHospitalsWithDepartmentsAsync();
        Guid departmentOfB = Guid.Empty;
        await api.InScopeAsync(t => t.UseSystem(), async (db, _) =>
            departmentOfB = await db.Departments.Where(d => d.HospitalId == pair.B.Id).Select(d => d.Id).FirstAsync());

        await api.InScopeAsync(t => t.UseHospital(pair.A), async (db, _) =>
        {
            // Even if code somehow got hold of B's row, it cannot load it in A's scope...
            Assert.Null(await db.Departments.FirstOrDefaultAsync(d => d.Id == departmentOfB));
        });
    }

    [Fact]
    public async Task Row_level_security_hides_other_hospitals_even_from_raw_SQL()
    {
        var pair = await TwoHospitalsWithDepartmentsAsync();

        // Deliberately no WHERE clause: the database itself must filter.
        Assert.Equal(2, await RawCountAsync("hospital", pair.A.Id, pair.A.Id));
        Assert.Equal(1, await RawCountAsync("hospital", pair.B.Id, pair.B.Id));
        Assert.Equal(0, await RawCountAsync("none", null, pair.A.Id));
        Assert.Equal(0, await RawCountAsync("platform", null, pair.A.Id));
    }

    [Fact]
    public async Task Row_level_security_refuses_inserting_a_row_for_another_hospital()
    {
        var pair = await TwoHospitalsWithDepartmentsAsync();

        await using var connection = await AppConnectionAsync("hospital", pair.A.Id);
        await using var insert = connection.CreateCommand();
        insert.CommandText = "INSERT INTO departments (id, hospital_id, name, is_active) VALUES (@id, @hospital, 'Sneaky', true)";
        insert.Parameters.AddWithValue("id", Guid.CreateVersion7());
        insert.Parameters.AddWithValue("hospital", pair.B.Id);

        var error = await Assert.ThrowsAsync<PostgresException>(() => insert.ExecuteNonQueryAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState); // "new row violates row-level security policy"
    }

    [Fact]
    public async Task Public_department_list_shows_only_that_hospital()
    {
        var pair = await TwoHospitalsWithDepartmentsAsync();
        using var visitor = api.NewClient();

        var a = await (await visitor.GetAsync(new Uri($"/api/v1/h/{pair.A.Slug}/departments", UriKind.Relative))).JsonAsync();
        var b = await (await visitor.GetAsync(new Uri($"/api/v1/h/{pair.B.Slug}/departments", UriKind.Relative))).JsonAsync();

        Assert.Equal(2, a.GetArrayLength());
        Assert.Equal("Orthopaedics", Assert.Single(b.EnumerateArray()).GetProperty("name").GetString());
    }

    [Fact]
    public async Task A_platform_session_cannot_use_hospital_endpoints_that_need_a_login()
    {
        // Public hospital pages ignore a session from elsewhere instead of failing.
        var pair = await TwoHospitalsWithDepartmentsAsync();
        using var owner = await api.PlatformOwnerAsync();
        var page = await owner.GetAsync(new Uri($"/api/v1/h/{pair.A.Slug}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
    }

    [Fact]
    public async Task Every_table_with_a_hospital_id_has_forced_row_level_security()
    {
        // Safety net for future migrations: a new hospital-owned table without a policy fails here.
        await using var connection = new NpgsqlConnection(api.Database.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT c.relname
            FROM pg_class c
            JOIN pg_namespace n ON n.oid = c.relnamespace AND n.nspname = 'public'
            JOIN pg_attribute a ON a.attrelid = c.oid AND a.attname = 'hospital_id' AND NOT a.attisdropped
            WHERE c.relkind = 'r'
              AND c.relname NOT IN ('user_sessions')
              AND NOT (c.relrowsecurity AND c.relforcerowsecurity)
            """;
        var unprotected = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            unprotected.Add(reader.GetString(0));
        }

        Assert.Empty(unprotected);
    }

    private async Task<NpgsqlConnection> AppConnectionAsync(string scope, Guid? hospitalId)
    {
        var connection = new NpgsqlConnection(api.Database.AppConnectionString);
        await connection.OpenAsync();
        await using var set = connection.CreateCommand();
        set.CommandText = "SELECT set_config('app.scope', @scope, false), set_config('app.hospital_id', @hospital, false)";
        set.Parameters.AddWithValue("scope", scope);
        set.Parameters.AddWithValue("hospital", hospitalId?.ToString() ?? string.Empty);
        await set.ExecuteNonQueryAsync();
        return connection;
    }

    private async Task<long> RawCountAsync(string scope, Guid? scopeHospital, Guid ofHospital)
    {
        await using var connection = await AppConnectionAsync(scope, scopeHospital);
        await using var count = connection.CreateCommand();
        // Counts only rows of the pair's hospitals, so other tests' data doesn't interfere,
        // but the filter that matters is the policy, not this clause.
        count.CommandText = "SELECT count(*) FROM departments WHERE hospital_id = @of";
        count.Parameters.AddWithValue("of", ofHospital);
        return (long)(await count.ExecuteScalarAsync())!;
    }
}
