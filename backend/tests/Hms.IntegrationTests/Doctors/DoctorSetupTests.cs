using System.Net;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Doctors;

[Collection(ApiTestGroup.Name)]
public sealed class DoctorSetupTests(ApiFixture api)
{
    [Fact]
    public async Task Management_adds_a_doctor_with_a_new_account_and_the_doctor_sees_their_profile()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync("Paediatrics");
        var (client, doctorId) = await world.SignedInDoctorAsync(dept, "Dr Hina Baig");

        var me = await (await client.GetAsync($"{world.Base}/me/doctor")).JsonAsync();
        Assert.Equal(doctorId, me.GetProperty("id").GetGuid());
        Assert.Equal("Paediatrics", me.GetProperty("departmentName").GetString());
        Assert.Equal(15, me.GetProperty("slotMinutes").GetInt32());

        using var anonymous = api.NewClient();
        var listed = await (await anonymous.GetAsync($"{world.Base}/doctors?departmentId={dept}")).JsonAsync();
        Assert.Equal("Dr Hina Baig", Assert.Single(listed.EnumerateArray()).GetProperty("fullName").GetString());
        var search = await (await anonymous.GetAsync($"{world.Base}/doctors?search=paed")).JsonAsync();
        Assert.Equal(1, search.GetArrayLength());
    }

    [Fact]
    public async Task An_existing_doctor_account_gets_one_profile_only()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (userId, _, _) = await world.CreateStaffAsync("Doctor", "Dr Existing");
        var unassigned = await (await world.Management.GetAsync($"{world.Base}/admin/doctors/unassigned-accounts")).JsonAsync();
        Assert.Contains(unassigned.EnumerateArray(), u => u.GetProperty("id").GetGuid() == userId);

        var body = new { userId, departmentId = dept, specialty = "Medicine", registrationNumber = "55555-P", consultationFee = 2000 };
        var created = await world.Management.PostJsonAsync($"{world.Base}/admin/doctors", body);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, (await created.JsonAsync()).GetProperty("temporaryPassword").ValueKind);

        var again = await world.Management.PostJsonAsync($"{world.Base}/admin/doctors", body with { registrationNumber = "66666-P" });
        Assert.Equal("doctor_profile_exists", await again.ProblemCodeAsync());

        var (managerId, _, _) = await world.CreateStaffAsync("Manager");
        var notDoctor = await world.Management.PostJsonAsync($"{world.Base}/admin/doctors", body with { userId = managerId, registrationNumber = "77777-P" });
        Assert.Equal(HttpStatusCode.BadRequest, notDoctor.StatusCode);
    }

    [Theory]
    [InlineData("registrationNumber", "x", 1500, 15)]
    [InlineData("consultationFee", "12345-P", -1, 15)]
    [InlineData("consultationFee", "12345-P", 99.5, 15)]
    [InlineData("slotMinutes", "12345-P", 1500, 7)]
    [InlineData("slotMinutes", "12345-P", 1500, 180)]
    public async Task Profile_mistakes_are_explained(string field, string registration, decimal fee, int slot)
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var response = await world.Management.PostJsonAsync($"{world.Base}/admin/doctors", new
        {
            newAccount = new { fullName = "Dr X", phone = HospitalWorld.NewPhone() },
            departmentId = dept,
            specialty = "Medicine",
            registrationNumber = registration,
            consultationFee = fee,
            slotMinutes = slot,
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty(field, out _));
        // Nothing was left behind: the staff list is still just management.
        var staff = await (await world.Management.GetAsync($"{world.Base}/staff")).JsonAsync();
        Assert.Equal(1, staff.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Registration_numbers_are_unique_in_the_hospital()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (first, _, _, _) = await world.CreateDoctorAsync(dept);
        var firstBody = await (await world.Management.GetAsync($"{world.Base}/admin/doctors/{first}")).JsonAsync();
        var response = await world.Management.PostJsonAsync($"{world.Base}/admin/doctors", new
        {
            newAccount = new { fullName = "Dr Copy", phone = HospitalWorld.NewPhone() },
            departmentId = dept,
            specialty = "Medicine",
            registrationNumber = firstBody.GetProperty("registrationNumber").GetString()!.ToLowerInvariant(),
            consultationFee = 100,
        });
        Assert.Equal("registration_exists", await response.ProblemCodeAsync());
    }

    [Fact]
    public async Task The_plan_limits_doctors()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var owner = await api.PlatformOwnerAsync();
        await owner.PutJsonAsync($"/api/v1/platform/hospitals/{world.Id}/plan",
            new { plan = "Basic", limits = new { maxDoctors = 1, maxStaff = 10, maxMonthlyAppointments = 100 } });
        var dept = await world.CreateDepartmentAsync();
        await world.CreateDoctorAsync(dept);
        var second = await world.Management.PostJsonAsync($"{world.Base}/admin/doctors", new
        {
            newAccount = new { fullName = "Dr Two", phone = HospitalWorld.NewPhone() },
            departmentId = dept,
            specialty = "Medicine",
            registrationNumber = "99999-Q",
            consultationFee = 100,
        });
        Assert.Equal("doctor_limit_reached", await second.ProblemCodeAsync());
    }

    [Fact]
    public async Task Weekly_schedules_allow_two_sessions_a_day_but_no_overlap_or_short_sessions()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (doctorId, _, _, _) = await world.CreateDoctorAsync(dept, slotMinutes: 20);
        var url = $"{world.Base}/admin/doctors/{doctorId}/schedule";

        var ok = await world.Management.PutJsonAsync(url, new
        {
            sessions = new[]
            {
                new { day = "Monday", start = "09:00", end = "13:00" },
                new { day = "Monday", start = "17:00", end = "21:00" },
                new { day = "Thursday", start = "10:00", end = "11:30" },
            },
        });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(3, (await ok.JsonAsync()).GetProperty("schedule").GetArrayLength());

        var overlap = await world.Management.PutJsonAsync(url, new
        {
            sessions = new[] { new { day = "Monday", start = "09:00", end = "13:00" }, new { day = "Monday", start = "12:00", end = "14:00" } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, overlap.StatusCode);

        var tooShort = await world.Management.PutJsonAsync(url, new { sessions = new[] { new { day = "Friday", start = "09:00", end = "09:15" } } });
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);

        // A longer slot than a session is refused too.
        var update = await world.Management.PutJsonAsync($"{world.Base}/admin/doctors/{doctorId}", new
        {
            departmentId = dept,
            specialty = "Medicine",
            registrationNumber = "88888-P",
            consultationFee = 1000,
            slotMinutes = 120,
            isAcceptingBookings = true,
        });
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
    }

    [Fact]
    public async Task Sessions_must_fit_the_department_hours()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync("Dental", new[] { new { day = "Monday", start = "09:00", end = "13:00" } });
        var (doctorId, _, _, _) = await world.CreateDoctorAsync(dept);
        var outside = await world.Management.PutJsonAsync($"{world.Base}/admin/doctors/{doctorId}/schedule",
            new { sessions = new[] { new { day = "Tuesday", start = "09:00", end = "11:00" } } });
        Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
        Assert.Contains("outside the opening hours", (await outside.JsonAsync()).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Managers_run_only_their_own_departments()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var mine = await world.CreateDepartmentAsync("Mine");
        var other = await world.CreateDepartmentAsync("Other");
        var (myDoctor, _, _, _) = await world.CreateDoctorAsync(mine, "Dr Mine");
        var (otherDoctor, _, _, _) = await world.CreateDoctorAsync(other, "Dr Other");
        var (manager, managerId, _) = await world.SignedInStaffAsync("Manager");
        await world.Management.PutJsonAsync($"{world.Base}/admin/departments/{mine}/managers", new { userIds = new[] { managerId } });

        var list = await (await manager.GetAsync($"{world.Base}/admin/doctors")).JsonAsync();
        Assert.Equal("Dr Mine", Assert.Single(list.EnumerateArray()).GetProperty("fullName").GetString());

        var schedule = new { sessions = new[] { new { day = "Monday", start = "09:00", end = "12:00" } } };
        Assert.Equal(HttpStatusCode.OK, (await manager.PutJsonAsync($"{world.Base}/admin/doctors/{myDoctor}/schedule", schedule)).StatusCode);
        var denied = await manager.PutJsonAsync($"{world.Base}/admin/doctors/{otherDoctor}/schedule", schedule);
        Assert.Equal("not_your_department", await denied.ProblemCodeAsync());

        // Profiles and fees are management's.
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PutJsonAsync($"{world.Base}/admin/doctors/{myDoctor}", new { })).StatusCode);
    }

    [Fact]
    public async Task Stopping_bookings_or_disabling_the_account_hides_the_doctor_from_patients()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (doctorId, userId, _, _) = await world.CreateDoctorAsync(dept);
        using var anonymous = api.NewClient();

        await world.Management.PostJsonAsync($"{world.Base}/staff/{userId}/disable");
        Assert.Equal(0, (await (await anonymous.GetAsync($"{world.Base}/doctors")).JsonAsync()).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"{world.Base}/doctors/{doctorId}")).StatusCode);

        // A doctor with a profile keeps the Doctor role.
        var demote = await world.Management.PutJsonAsync($"{world.Base}/staff/{userId}", new { fullName = "Dr Sara Ahmed", role = "Manager" });
        Assert.Equal("has_doctor_profile", await demote.ProblemCodeAsync());
    }
}
