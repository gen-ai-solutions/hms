using System.Net;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Accounts;

[Collection(ApiTestGroup.Name)]
public sealed class RegistrationAndLoginTests(ApiFixture api)
{
    [Fact]
    public async Task Patient_signs_up_is_signed_in_and_gets_a_medical_record_number()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, phone, me) = await world.RegisterPatientAsync("  Ayesha Khan ");

        Assert.Equal("Ayesha Khan", me.GetProperty("fullName").GetString());
        Assert.Equal("Patient", me.GetProperty("role").GetString());
        Assert.Equal(HospitalWorld.E164(phone), me.GetProperty("phone").GetString());
        Assert.False(me.GetProperty("mustChangePassword").GetBoolean());

        var patients = await (await client.GetAsync($"{world.Base}/me/patients")).JsonAsync();
        Assert.Equal(1, patients.GetArrayLength());
        Assert.Equal("MRN-000001", patients[0].GetProperty("medicalRecordNumber").GetString());
        Assert.True(patients[0].GetProperty("isAccountHolder").GetBoolean());
    }

    [Fact]
    public async Task Medical_record_numbers_are_unique_and_sequential_under_concurrent_sign_ups()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var tasks = Enumerable.Range(0, 8).Select(_ => world.RegisterPatientAsync()).ToList();
        var results = await Task.WhenAll(tasks);

        var numbers = new List<string>();
        foreach (var (client, _, _) in results)
        {
            var list = await (await client.GetAsync($"{world.Base}/me/patients")).JsonAsync();
            numbers.Add(list[0].GetProperty("medicalRecordNumber").GetString()!);
        }

        Assert.Equal(Enumerable.Range(1, 8).Select(i => $"MRN-{i:D6}").Order(), numbers.Order());
    }

    [Fact]
    public async Task Each_hospital_numbers_its_own_patients_from_one()
    {
        using var first = await HospitalWorld.CreateAsync(api);
        using var second = await HospitalWorld.CreateAsync(api);
        await first.RegisterPatientAsync();
        var (client, _, _) = await second.RegisterPatientAsync();

        var list = await (await client.GetAsync($"{second.Base}/me/patients")).JsonAsync();
        Assert.Equal("MRN-000001", list[0].GetProperty("medicalRecordNumber").GetString());
    }

    [Fact]
    public async Task A_phone_number_can_sign_up_once_per_hospital_but_at_several_hospitals()
    {
        using var first = await HospitalWorld.CreateAsync(api);
        using var second = await HospitalWorld.CreateAsync(api);
        var phone = HospitalWorld.NewPhone();
        await first.RegisterPatientAsync(phone: phone);

        using var again = api.NewClient();
        var duplicate = await again.PostJsonAsync($"{first.Base}/auth/register", new
        {
            fullName = "Someone Else",
            phone = "+92" + phone[1..],
            password = HospitalWorld.Password,
            dateOfBirth = "1980-01-01",
            sex = "Female",
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("phone_registered", await duplicate.ProblemCodeAsync());

        await second.RegisterPatientAsync(phone: phone); // a different hospital: allowed
    }

    [Theory]
    [InlineData("", "03451234567", "a-good-password-1", "1990-01-01", "Male", "fullName")]
    [InlineData("Ali", "12345", "a-good-password-1", "1990-01-01", "Male", "phone")]
    [InlineData("Ali", "02134567890", "a-good-password-1", "1990-01-01", "Male", "phone")]
    [InlineData("Ali", "03451234567", "short", "1990-01-01", "Male", "password")]
    [InlineData("Ali", "03451234567", "password123", "1990-01-01", "Male", "password")]
    [InlineData("Ali", "03451234567", "aaaaaaaaaa", "1990-01-01", "Male", "password")]
    [InlineData("Ali", "03451234567", "a-good-password-1", null, "Male", "dateOfBirth")]
    [InlineData("Ali", "03451234567", "a-good-password-1", "2999-01-01", "Male", "dateOfBirth")]
    [InlineData("Ali", "03451234567", "a-good-password-1", "1990-01-01", null, "sex")]
    public async Task Sign_up_explains_what_is_wrong(string name, string phone, string password, string? dob, string? sex, string field)
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var client = api.NewClient();
        var response = await client.PostJsonAsync($"{world.Base}/auth/register",
            new { fullName = name, phone, password, dateOfBirth = dob, sex });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.JsonAsync();
        Assert.True(body.GetProperty("errors").TryGetProperty(field, out _), $"Expected an error on {field}: {body}");
        // A failed sign-up leaves nothing behind: the number is still free.
        if (field != "phone")
        {
            await world.RegisterPatientAsync(phone: phone);
        }
    }

    [Fact]
    public async Task Login_accepts_any_way_of_writing_the_phone_number()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, phone, _) = await world.RegisterPatientAsync();
        foreach (var written in new[] { phone, "+92" + phone[1..], "92" + phone[1..], $"{phone[..4]} {phone[4..]}", $"{phone[..4]}-{phone[4..]}" })
        {
            using var client = api.NewClient();
            var login = await world.LoginAsync(client, written, HospitalWorld.Password);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }
    }

    [Fact]
    public async Task An_account_only_works_at_its_own_hospital()
    {
        using var first = await HospitalWorld.CreateAsync(api);
        using var second = await HospitalWorld.CreateAsync(api);
        var (client, phone, _) = await first.RegisterPatientAsync();

        using var other = api.NewClient();
        var login = await second.LoginAsync(other, phone, HospitalWorld.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        // The first hospital's session is refused at the second hospital.
        var wrong = await client.GetAsync($"{second.Base}/me/patients");
        Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        Assert.Equal("wrong_hospital", await wrong.ProblemCodeAsync());
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, _, _) = await world.RegisterPatientAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostJsonAsync($"{world.Base}/auth/logout")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"{world.Base}/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_password()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, phone, _) = await world.RegisterPatientAsync();
        using var client = api.NewClient();
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await world.LoginAsync(client, phone, "wrong-password-x")).StatusCode);
        }

        var fifth = await world.LoginAsync(client, phone, "wrong-password-x");
        Assert.Equal(HttpStatusCode.Forbidden, fifth.StatusCode);
        Assert.Equal("locked_out", await fifth.ProblemCodeAsync());
        var right = await world.LoginAsync(client, phone, HospitalWorld.Password);
        Assert.Equal("locked_out", await right.ProblemCodeAsync());
    }

    [Fact]
    public async Task Sign_up_is_refused_at_a_paused_hospital()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var owner = await api.PlatformOwnerAsync();
        await owner.PostJsonAsync($"/api/v1/platform/hospitals/{world.Id}/pause");

        using var client = api.NewClient();
        var response = await client.PostJsonAsync($"{world.Base}/auth/register",
            new { fullName = "Ali", phone = HospitalWorld.NewPhone(), password = HospitalWorld.Password, dateOfBirth = "1990-01-01", sex = "Male" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("hospital_paused", await response.ProblemCodeAsync());
    }
}
