using System.Net;
using Hms.IntegrationTests.Infrastructure;
using Npgsql;

namespace Hms.IntegrationTests.Audit;

[Collection(ApiTestGroup.Name)]
public sealed class AuditLogTests(ApiFixture api)
{
    [Fact]
    public async Task Logins_failed_logins_and_account_changes_are_recorded_with_who_did_them()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, phone, temporary) = await world.CreateStaffAsync("Doctor", "Dr Audit");
        using var client = api.NewClient();
        await world.LoginAsync(client, phone, "not-the-password");
        await world.LoginAndChangePasswordAsync(client, phone, temporary);
        await world.Management.PutJsonAsync($"{world.Base}/staff/{doctorId}", new { fullName = "Dr Audit", role = "Manager" });

        var log = await (await world.Management.GetAsync($"{world.Base}/audit?entityType=User&entityId={doctorId}&pageSize=50")).JsonAsync();
        var actions = log.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("action").GetString()).ToList();
        Assert.Contains("Create", actions);
        Assert.Contains("LoginFailed", actions);
        Assert.Contains("Login", actions);
        Assert.Contains("PasswordChanged", actions);
        Assert.Contains("RoleChanged", actions);

        var roleChange = log.GetProperty("items").EnumerateArray().First(e => e.GetProperty("action").GetString() == "RoleChanged");
        Assert.Equal("Mona Management", roleChange.GetProperty("userName").GetString());
        Assert.Equal("Management", roleChange.GetProperty("userRole").GetString());
        Assert.Equal("Doctor", roleChange.GetProperty("details").GetProperty("role").GetProperty("before").GetString());
        Assert.Equal("Manager", roleChange.GetProperty("details").GetProperty("role").GetProperty("after").GetString());

        // Nothing secret ever reaches the log.
        var all = await (await world.Management.GetAsync($"{world.Base}/audit?pageSize=100")).JsonAsync();
        var text = all.ToString();
        Assert.DoesNotContain("passwordHash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(temporary, text, StringComparison.Ordinal);
        Assert.DoesNotContain(HospitalWorld.Password, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Patient_record_changes_record_before_and_after_but_mask_the_national_id()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, phone, _) = await world.RegisterPatientAsync("Before Name");
        var id = (await (await client.GetAsync($"{world.Base}/me/patients")).JsonAsync())[0].GetProperty("id").GetGuid();
        await client.PutJsonAsync($"{world.Base}/me/patients/{id}", new
        {
            fullName = "After Name",
            phone,
            dateOfBirth = "1990-05-17",
            sex = "Male",
            noKnownAllergies = true,
            nationalId = "42101-1234567-1",
        });
        await client.GetAsync($"{world.Base}/me/patients/{id}");

        var log = await (await world.Management.GetAsync($"{world.Base}/audit?entityType=Patient&entityId={id}")).JsonAsync();
        var entries = log.GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(entries, e => e.GetProperty("action").GetString() == "View");
        var update = entries.First(e => e.GetProperty("action").GetString() == "Update");
        var details = update.GetProperty("details");
        Assert.Equal("Before Name", details.GetProperty("fullName").GetProperty("before").GetString());
        Assert.Equal("After Name", details.GetProperty("fullName").GetProperty("after").GetString());
        Assert.True(details.GetProperty("nationalIdEncrypted").GetProperty("changed").GetBoolean());
        Assert.Equal("1", details.GetProperty("nationalIdLast4").GetProperty("after").GetString()![^1..]);
        Assert.DoesNotContain("4210112345671", log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_log_cannot_be_changed_or_deleted_even_by_the_table_owner()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        await world.RegisterPatientAsync();

        foreach (var sql in new[]
        {
            "UPDATE audit_log SET action = 'View' WHERE hospital_id = @h",
            "DELETE FROM audit_log WHERE hospital_id = @h",
            "TRUNCATE audit_log",
        })
        {
            await using var connection = new NpgsqlConnection(api.Database.OwnerConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.AddWithValue("h", world.Id);
            var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
            Assert.Contains("append-only", error.MessageText, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Search_filters_by_action_and_time_and_pages_newest_first()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, phone, _) = await world.RegisterPatientAsync();
        var start = DateTimeOffset.UtcNow.AddMinutes(-5);
        using var client = api.NewClient();
        for (var i = 0; i < 3; i++)
        {
            await world.LoginAsync(client, phone, HospitalWorld.Password);
        }

        var logins = await (await world.Management.GetAsync(
            $"{world.Base}/audit?action=Login&from={Uri.EscapeDataString(start.ToString("O"))}&pageSize=2")).JsonAsync();
        // Management's own login, the patient's sign-in at registration and three more.
        Assert.Equal(5, logins.GetProperty("totalCount").GetInt32());
        var items = logins.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.True(items[0].GetProperty("id").GetInt64() > items[1].GetProperty("id").GetInt64());

        var future = await (await world.Management.GetAsync(
            $"{world.Base}/audit?from={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(1).ToString("O"))}")).JsonAsync();
        Assert.Equal(0, future.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Each_hospital_sees_only_its_own_log()
    {
        using var first = await HospitalWorld.CreateAsync(api);
        using var second = await HospitalWorld.CreateAsync(api);
        var log = await (await second.Management.GetAsync($"{second.Base}/audit?entityId={first.ManagementId}")).JsonAsync();
        Assert.Equal(0, log.GetProperty("totalCount").GetInt32());
    }
}
