using System.Net;
using System.Text.Json;
using Hms.IntegrationTests.Platform;

namespace Hms.IntegrationTests.Infrastructure;

/// <summary>
/// A fresh hospital with a signed-in management user, plus helpers to add staff and
/// patients. Every test gets its own, so tests never share accounts.
/// </summary>
public sealed class HospitalWorld : IDisposable
{
    private static int _phoneCounter = Random.Shared.Next(1_000_000, 8_000_000);
    private readonly ApiFixture _api;
    private readonly List<HttpClient> _clients = [];

    private HospitalWorld(ApiFixture api, Guid id, string slug, HttpClient management, Guid managementId)
    {
        _api = api;
        Id = id;
        Slug = slug;
        Management = management;
        ManagementId = managementId;
        _clients.Add(management);
    }

    public Guid Id { get; }

    public string Slug { get; }

    public string Base => $"/api/v1/h/{Slug}";

    public HttpClient Management { get; }

    public Guid ManagementId { get; }

    public const string Password = "a-good-password-1";

    /// <summary>A new, unused Pakistani mobile number in local format (03xx...).</summary>
    public static string NewPhone() => $"0345{Interlocked.Increment(ref _phoneCounter):D7}";

    public static string E164(string local) => "+92" + local[1..];

    public static async Task<HospitalWorld> CreateAsync(ApiFixture api, object? hospital = null)
    {
        ArgumentNullException.ThrowIfNull(api);
        using var owner = await api.PlatformOwnerAsync();
        var slug = ApiFixture.UniqueSlug("hw");
        var created = await PlatformHospitalTests.CreateAsync(owner, slug, extra: hospital is null ? null : Merge(hospital, slug));
        var id = created.GetProperty("id").GetGuid();

        var phone = NewPhone();
        var account = await owner.PostJsonAsync($"/api/v1/platform/hospitals/{id}/management-accounts",
            new { fullName = "Mona Management", phone });
        Assert.Equal(HttpStatusCode.Created, account.StatusCode);
        var body = await account.JsonAsync();
        var temporary = body.GetProperty("temporaryPassword").GetString()!;
        var managementId = body.GetProperty("staff").GetProperty("id").GetGuid();

        var client = api.NewClient();
        var world = new HospitalWorld(api, id, slug, client, managementId);
        await world.LoginAndChangePasswordAsync(client, phone, temporary);
        return world;
    }

    private static Dictionary<string, object?> Merge(object hospital, string slug)
    {
        var dict = JsonSerializer.Deserialize<Dictionary<string, object?>>(JsonSerializer.Serialize(hospital, ApiFixture.Json), ApiFixture.Json)!;
        dict["slug"] = slug;
        dict.TryAdd("name", "World Hospital");
        return dict;
    }

    public HttpClient NewClient()
    {
        var client = _api.NewClient();
        _clients.Add(client);
        return client;
    }

    public async Task<HttpResponseMessage> LoginAsync(HttpClient client, string phone, string password)
    {
        ArgumentNullException.ThrowIfNull(client);
        return await client.PostJsonAsync($"{Base}/auth/login", new { phone, password });
    }

    /// <summary>Logs in with a temporary password and replaces it with <see cref="Password"/>.</summary>
    public async Task LoginAndChangePasswordAsync(HttpClient client, string phone, string temporary)
    {
        var login = await LoginAsync(client, phone, temporary);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var change = await client.PostJsonAsync($"{Base}/auth/change-password", new { currentPassword = temporary, newPassword = Password });
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
    }

    /// <summary>Management creates a staff account; returns its id, phone and temporary password.</summary>
    public async Task<(Guid Id, string Phone, string Temporary)> CreateStaffAsync(string role, string name = "Staff Member", string? phone = null)
    {
        phone ??= NewPhone();
        var response = await Management.PostJsonAsync($"{Base}/staff", new { fullName = name, phone, role });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.JsonAsync();
        return (body.GetProperty("staff").GetProperty("id").GetGuid(), phone, body.GetProperty("temporaryPassword").GetString()!);
    }

    /// <summary>A staff member, signed in with their own password.</summary>
    public async Task<(HttpClient Client, Guid Id, string Phone)> SignedInStaffAsync(string role, string name = "Staff Member")
    {
        var (id, phone, temporary) = await CreateStaffAsync(role, name);
        var client = NewClient();
        await LoginAndChangePasswordAsync(client, phone, temporary);
        return (client, id, phone);
    }

    /// <summary>Registers a patient through the public sign-up; the client is signed in.</summary>
    public async Task<(HttpClient Client, string Phone, JsonElement Me)> RegisterPatientAsync(string name = "Ali Patient", string? phone = null)
    {
        phone ??= NewPhone();
        var client = NewClient();
        var response = await client.PostJsonAsync($"{Base}/auth/register", new
        {
            fullName = name,
            phone,
            password = Password,
            dateOfBirth = "1990-05-17",
            sex = "Male",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (client, phone, await response.JsonAsync());
    }

    /// <summary>Management adds a department; returns its id.</summary>
    public async Task<Guid> CreateDepartmentAsync(string name = "General Medicine", object? openingHours = null)
    {
        var response = await Management.PostJsonAsync($"{Base}/admin/departments", new { name, openingHours });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.JsonAsync()).GetProperty("id").GetGuid();
    }

    private static int _registrationCounter;

    /// <summary>Management adds a doctor with a new account; returns profile id, user id, phone and temporary password.</summary>
    public async Task<(Guid DoctorId, Guid UserId, string Phone, string Temporary)> CreateDoctorAsync(
        Guid departmentId, string name = "Dr Sara Ahmed", int slotMinutes = 15, decimal fee = 1500)
    {
        var phone = NewPhone();
        var response = await Management.PostJsonAsync($"{Base}/admin/doctors", new
        {
            newAccount = new { fullName = name, phone },
            departmentId,
            specialty = "General practice",
            registrationNumber = $"{Interlocked.Increment(ref _registrationCounter) + 10000}-P",
            consultationFee = fee,
            slotMinutes,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.JsonAsync();
        var doctor = body.GetProperty("doctor");
        return (doctor.GetProperty("id").GetGuid(), doctor.GetProperty("userId").GetGuid(), phone,
            body.GetProperty("temporaryPassword").GetString()!);
    }

    /// <summary>A doctor with a profile, signed in with their own password.</summary>
    public async Task<(HttpClient Client, Guid DoctorId)> SignedInDoctorAsync(Guid departmentId, string name = "Dr Sara Ahmed")
    {
        var (doctorId, _, phone, temporary) = await CreateDoctorAsync(departmentId, name);
        var client = NewClient();
        await LoginAndChangePasswordAsync(client, phone, temporary);
        return (client, doctorId);
    }

    /// <summary>Every day of the week, 00:00 to 23:45: a doctor who always has slots, whatever time the tests run.</summary>
    public static readonly object[] AllDay =
        [.. Enum.GetNames<DayOfWeek>().Select(d => new { day = d, start = "00:00", end = "23:45" })];

    /// <summary>A department and a doctor with slots every day; returns the doctor's id and the department's.</summary>
    public async Task<(Guid DoctorId, Guid DepartmentId)> BookableDoctorAsync(string name = "Dr Always Open", int slotMinutes = 15, decimal fee = 1500)
    {
        var dept = await CreateDepartmentAsync($"Dept {Guid.NewGuid():N}"[..20]);
        var (doctorId, _, _, _) = await CreateDoctorAsync(dept, name, slotMinutes, fee);
        var schedule = await Management.PutJsonAsync($"{Base}/admin/doctors/{doctorId}/schedule", new { sessions = AllDay });
        Assert.Equal(HttpStatusCode.OK, schedule.StatusCode);
        return (doctorId, dept);
    }

    /// <summary>The free slots of one local day, <paramref name="daysAhead"/> days from today.</summary>
    public async Task<List<DateTimeOffset>> SlotsAsync(HttpClient client, Guid doctorId, int daysAhead, bool desk = false)
    {
        var from = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5)).AddDays(daysAhead).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var url = desk ? $"{Base}/desk/doctors/{doctorId}/slots?from={from}&days=1" : $"{Base}/doctors/{doctorId}/slots?from={from}&days=1";
        var body = await (await client.GetAsync(url)).JsonAsync();
        return [.. body.GetProperty("days")[0].GetProperty("slots").EnumerateArray().Select(x => x.GetProperty("startsAt").GetDateTimeOffset())];
    }

    /// <summary>The patient's own record id (the account holder).</summary>
    public async Task<Guid> MyPatientIdAsync(HttpClient patient) =>
        (await (await patient.GetAsync($"{Base}/me/patients")).JsonAsync())[0].GetProperty("id").GetGuid();

    /// <summary>A doctor with slots every day, signed in.</summary>
    public async Task<(HttpClient Client, Guid DoctorId, Guid DepartmentId)> BookableSignedInDoctorAsync(string name = "Dr Queue Keeper", decimal fee = 1500)
    {
        var dept = await CreateDepartmentAsync($"Dept {Guid.NewGuid():N}"[..20]);
        var (doctorId, _, phone, temporary) = await CreateDoctorAsync(dept, name, 15, fee);
        var schedule = await Management.PutJsonAsync($"{Base}/admin/doctors/{doctorId}/schedule", new { sessions = AllDay });
        Assert.Equal(HttpStatusCode.OK, schedule.StatusCode);
        var client = NewClient();
        await LoginAndChangePasswordAsync(client, phone, temporary);
        return (client, doctorId, dept);
    }

    /// <summary>A patient record with no account, registered at the desk.</summary>
    public async Task<Guid> DeskPatientAsync(string name = "Walk In Patient")
    {
        var created = await Management.PostJsonAsync($"{Base}/desk/patients",
            new { fullName = name, phone = NewPhone(), dateOfBirth = "1980-05-05", sex = "Male" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await created.JsonAsync()).GetProperty("id").GetGuid();
    }

    /// <summary>
    /// Moves an appointment's time directly in the database, as if the clock had moved on.
    /// The API never lets anyone book in the past, so this is how tests reach "the slot has ended".
    /// </summary>
    public Task SetAppointmentTimeAsync(Guid appointmentId, DateTimeOffset startsAt, DateTimeOffset endsAt, DateOnly localDate) =>
        _api.InScopeAsync(t => t.UseSystem(), async (db, _) =>
            await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlAsync(db.Database,
                $"UPDATE appointments SET starts_at = {startsAt.ToUniversalTime()}, ends_at = {endsAt.ToUniversalTime()}, local_date = {localDate} WHERE id = {appointmentId}"));

    /// <summary>Today in the hospital's time zone (tests use Asia/Karachi).</summary>
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5));

    public async Task<HttpResponseMessage> BookAsync(HttpClient patient, Guid patientId, Guid doctorId, DateTimeOffset startsAt, string? reason = null) =>
        await patient.PostJsonAsync($"{Base}/me/appointments", new { patientId, doctorId, startsAt, reason });

    public void Dispose()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }
    }
}
