using System.Net;
using Hms.IntegrationTests.Infrastructure;
using Npgsql;

namespace Hms.IntegrationTests.Patients;

[Collection(ApiTestGroup.Name)]
public sealed class MyPatientsTests(ApiFixture api)
{
    private static object FullProfile(string phone, object? overrides = null) => overrides ?? new
    {
        fullName = "Ali Raza",
        phone,
        email = "ali@example.com",
        dateOfBirth = "1985-03-02",
        sex = "Male",
        bloodGroup = "BPositive",
        allergies = new object[]
        {
            new { code = "penicillins", severity = "Severe" },
            new { code = "other", severity = "Mild", description = "Strawberries" },
        },
        noKnownAllergies = false,
        emergencyContact = new { name = "Sana Raza", relationship = "Wife", phone = "0300 7654321" },
        nationalId = "42101-1234567-1",
        receiveReminders = false,
    };

    [Fact]
    public async Task A_patient_fills_in_their_profile_and_the_national_id_is_stored_encrypted()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, phone, _) = await world.RegisterPatientAsync();
        var me = (await (await client.GetAsync($"{world.Base}/me/patients")).JsonAsync())[0];
        var id = me.GetProperty("id").GetGuid();

        var updated = await client.PutJsonAsync($"{world.Base}/me/patients/{id}", FullProfile(phone));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var body = await updated.JsonAsync();
        Assert.Equal("BPositive", body.GetProperty("bloodGroup").GetString());
        Assert.Equal(2, body.GetProperty("allergies").GetArrayLength());
        Assert.Equal("Penicillins (e.g. amoxicillin)", body.GetProperty("allergies")[0].GetProperty("name").GetString());
        Assert.Equal("Wife", body.GetProperty("emergencyContact").GetProperty("relationship").GetString());
        Assert.Equal("+923007654321", body.GetProperty("emergencyContact").GetProperty("phone").GetString());
        Assert.Equal("*****-****567-1", body.GetProperty("nationalIdMasked").GetString());
        Assert.False(body.GetProperty("receiveReminders").GetBoolean());

        await using var connection = new NpgsqlConnection(api.Database.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT national_id_encrypted FROM patients WHERE id = @id";
        command.Parameters.AddWithValue("id", id);
        var stored = (string)(await command.ExecuteScalarAsync())!;
        Assert.DoesNotContain("4210112345671", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("42101", stored, StringComparison.Ordinal);
    }

    [Fact]
    public async Task National_id_can_be_left_alone_or_removed()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, phone, _) = await world.RegisterPatientAsync();
        var id = (await (await client.GetAsync($"{world.Base}/me/patients")).JsonAsync())[0].GetProperty("id").GetGuid();
        await client.PutJsonAsync($"{world.Base}/me/patients/{id}", FullProfile(phone));

        var unchanged = await (await client.PutJsonAsync($"{world.Base}/me/patients/{id}", new
        {
            fullName = "Ali Raza",
            phone,
            dateOfBirth = "1985-03-02",
            sex = "Male",
            noKnownAllergies = true,
            nationalId = (string?)null,
        })).JsonAsync();
        Assert.Equal("*****-****567-1", unchanged.GetProperty("nationalIdMasked").GetString());
        Assert.Equal(0, unchanged.GetProperty("allergies").GetArrayLength());
        Assert.True(unchanged.GetProperty("noKnownAllergies").GetBoolean());

        var removed = await (await client.PutJsonAsync($"{world.Base}/me/patients/{id}", new
        {
            fullName = "Ali Raza",
            phone,
            dateOfBirth = "1985-03-02",
            sex = "Male",
            noKnownAllergies = true,
            nationalId = "",
        })).JsonAsync();
        Assert.Equal(System.Text.Json.JsonValueKind.Null, removed.GetProperty("nationalIdMasked").ValueKind);
    }

    [Theory]
    [InlineData("allergies[0]", """{"allergies":[{"code":"unicorn"}]}""")]
    [InlineData("allergies[0]", """{"allergies":[{"code":"other"}]}""")]
    [InlineData("allergies", """{"allergies":[{"code":"aspirin"},{"code":"aspirin"}]}""")]
    [InlineData("noKnownAllergies", """{"allergies":[{"code":"aspirin"}],"noKnownAllergies":true}""")]
    [InlineData("nationalId", """{"nationalId":"12345"}""")]
    [InlineData("emergencyContact.phone", """{"emergencyContact":{"name":"Sana","relationship":"Wife","phone":"999"}}""")]
    [InlineData("email", """{"email":"not-an-email"}""")]
    [InlineData("dateOfBirth", """{"dateOfBirth":"1850-01-01"}""")]
    public async Task Profile_mistakes_are_explained_field_by_field(string field, string patch)
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, phone, _) = await world.RegisterPatientAsync();
        var id = (await (await client.GetAsync($"{world.Base}/me/patients")).JsonAsync())[0].GetProperty("id").GetGuid();

        var body = System.Text.Json.Nodes.JsonNode.Parse($$"""{"fullName":"Ali","phone":"{{phone}}","dateOfBirth":"1985-03-02","sex":"Male"}""")!.AsObject();
        foreach (var (key, value) in System.Text.Json.Nodes.JsonNode.Parse(patch)!.AsObject())
        {
            body[key] = value?.DeepClone();
        }

        using var content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
        var response = await client.PutAsync($"{world.Base}/me/patients/{id}", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.JsonAsync()).GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out _), $"Expected an error on {field}: {errors}");
    }

    [Fact]
    public async Task Family_members_share_the_account_and_get_their_own_record_numbers()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, phone, _) = await world.RegisterPatientAsync("Fatima Noor");

        var child = await client.PostJsonAsync($"{world.Base}/me/patients", new { fullName = "Zain Noor", dateOfBirth = "2019-08-01", sex = "Male" });
        Assert.Equal(HttpStatusCode.Created, child.StatusCode);
        var body = await child.JsonAsync();
        Assert.False(body.GetProperty("isAccountHolder").GetBoolean());
        Assert.Equal(HospitalWorld.E164(phone), body.GetProperty("phone").GetString());
        Assert.Equal("MRN-000002", body.GetProperty("medicalRecordNumber").GetString());

        var list = await (await client.GetAsync($"{world.Base}/me/patients")).JsonAsync();
        Assert.Equal(["Fatima Noor", "Zain Noor"], list.EnumerateArray().Select(p => p.GetProperty("fullName").GetString()));
    }

    [Fact]
    public async Task One_account_looks_after_at_most_ten_people()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, _, _) = await world.RegisterPatientAsync();
        for (var i = 0; i < 9; i++)
        {
            var added = await client.PostJsonAsync($"{world.Base}/me/patients", new { fullName = $"Child {i}", dateOfBirth = "2015-01-01", sex = "Female" });
            Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        }

        var tooMany = await client.PostJsonAsync($"{world.Base}/me/patients", new { fullName = "One More", dateOfBirth = "2015-01-01", sex = "Female" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooMany.StatusCode);
        Assert.Equal("family_limit_reached", await tooMany.ProblemCodeAsync());
    }

    [Fact]
    public async Task Another_patients_record_is_simply_not_found()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (first, _, _) = await world.RegisterPatientAsync();
        var (second, phone, _) = await world.RegisterPatientAsync();
        var secondId = (await (await second.GetAsync($"{world.Base}/me/patients")).JsonAsync())[0].GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await first.GetAsync($"{world.Base}/me/patients/{secondId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await first.PutJsonAsync($"{world.Base}/me/patients/{secondId}", FullProfile(phone))).StatusCode);
    }

    [Fact]
    public async Task Concurrent_edits_of_the_same_record_do_not_silently_overwrite()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, phone, _) = await world.RegisterPatientAsync();
        var id = (await (await client.GetAsync($"{world.Base}/me/patients")).JsonAsync())[0].GetProperty("id").GetGuid();

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => client.PutJsonAsync($"{world.Base}/me/patients/{id}", new
        {
            fullName = $"Name {i}",
            phone,
            dateOfBirth = "1985-03-02",
            sex = "Male",
            noKnownAllergies = true,
        })));

        Assert.All(results, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        Assert.Contains(results, r => r.StatusCode == HttpStatusCode.OK);
    }
}
