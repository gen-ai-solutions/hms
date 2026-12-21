using System.Net;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Setup;

[Collection(ApiTestGroup.Name)]
public sealed class HospitalSetupTests(ApiFixture api)
{
    private static readonly object[] WeekdayMornings =
    [
        new { day = "Monday", start = "09:00", end = "13:00" },
        new { day = "Tuesday", start = "09:00", end = "13:00" },
        new { day = "Wednesday", start = "09:00", end = "13:00" },
    ];

    [Fact]
    public async Task Settings_start_with_the_plan_defaults_and_can_be_changed()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var settings = await (await world.Management.GetAsync($"{world.Base}/admin/settings")).JsonAsync();
        Assert.Equal(120, settings.GetProperty("cancellationCutoffMinutes").GetInt32());
        Assert.Equal(30, settings.GetProperty("bookingWindowDays").GetInt32());
        Assert.Equal(0, settings.GetProperty("openingHours").GetArrayLength());

        var updated = await world.Management.PutJsonAsync($"{world.Base}/admin/settings", new
        {
            openingHours = new object[]
            {
                new { day = "Monday", start = "17:00", end = "21:00" },
                new { day = "Monday", start = "08:00", end = "14:00" },
                new { day = "Saturday", start = "09:00", end = "13:00" },
            },
            cancellationCutoffMinutes = 240,
            bookingWindowDays = 14,
            minimumNoticeMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var body = await updated.JsonAsync();
        Assert.Equal(240, body.GetProperty("cancellationCutoffMinutes").GetInt32());
        // Sorted by day then start time.
        Assert.Equal("08:00:00", body.GetProperty("openingHours")[0].GetProperty("start").GetString());
    }

    [Theory]
    [InlineData("""{"openingHours":[{"day":"Monday","start":"13:00","end":"09:00"}],"cancellationCutoffMinutes":120,"bookingWindowDays":30,"minimumNoticeMinutes":0}""", "openingHours[0]")]
    [InlineData("""{"openingHours":[{"day":"Monday","start":"09:00","end":"13:00"},{"day":"Monday","start":"12:00","end":"15:00"}],"cancellationCutoffMinutes":120,"bookingWindowDays":30,"minimumNoticeMinutes":0}""", "openingHours[1]")]
    [InlineData("""{"openingHours":[],"cancellationCutoffMinutes":-5,"bookingWindowDays":30,"minimumNoticeMinutes":0}""", "cancellationCutoffMinutes")]
    [InlineData("""{"openingHours":[],"cancellationCutoffMinutes":120,"bookingWindowDays":0,"minimumNoticeMinutes":0}""", "bookingWindowDays")]
    public async Task Bad_settings_are_explained(string json, string field)
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        var response = await world.Management.PutAsync($"{world.Base}/admin/settings", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Holidays_are_one_per_date_and_can_be_removed()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var added = await world.Management.PostJsonAsync($"{world.Base}/admin/holidays", new { date, name = "Eid ul-Fitr" });
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var again = await world.Management.PostJsonAsync($"{world.Base}/admin/holidays", new { date, name = "Again" });
        Assert.Equal("holiday_exists", await again.ProblemCodeAsync());
        var past = await world.Management.PostJsonAsync($"{world.Base}/admin/holidays", new { date = "2020-01-01", name = "Old" });
        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);

        var id = (await added.JsonAsync()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await world.Management.DeleteAsync($"{world.Base}/admin/holidays/{id}")).StatusCode);
        Assert.Equal(0, (await (await world.Management.GetAsync($"{world.Base}/admin/holidays")).JsonAsync()).GetArrayLength());
    }

    [Fact]
    public async Task Departments_have_unique_names_own_hours_and_managers()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var id = await world.CreateDepartmentAsync("Cardiology", WeekdayMornings);
        var duplicate = await world.Management.PostJsonAsync($"{world.Base}/admin/departments", new { name = " cardiology " });
        Assert.Equal("department_exists", await duplicate.ProblemCodeAsync());

        var (managerId, _, _) = await world.CreateStaffAsync("Manager", "Bilal Desk");
        var (doctorUser, _, _) = await world.CreateStaffAsync("Doctor", "Not A Manager");
        var wrong = await world.Management.PutJsonAsync($"{world.Base}/admin/departments/{id}/managers", new { userIds = new[] { doctorUser } });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);

        var set = await world.Management.PutJsonAsync($"{world.Base}/admin/departments/{id}/managers", new { userIds = new[] { managerId } });
        var body = await set.JsonAsync();
        Assert.Equal("Bilal Desk", body.GetProperty("managers")[0].GetProperty("fullName").GetString());
        Assert.Equal(3, body.GetProperty("openingHours").GetArrayLength());

        // The public list shows active departments only.
        await world.Management.PostJsonAsync($"{world.Base}/admin/departments/{id}/deactivate");
        using var anonymous = api.NewClient();
        Assert.Equal(0, (await (await anonymous.GetAsync($"{world.Base}/departments")).JsonAsync()).GetArrayLength());
    }

    [Fact]
    public async Task A_department_with_doctors_taking_bookings_cannot_be_closed()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var id = await world.CreateDepartmentAsync();
        await world.CreateDoctorAsync(id);
        var response = await world.Management.PostJsonAsync($"{world.Base}/admin/departments/{id}/deactivate");
        Assert.Equal("department_has_doctors", await response.ProblemCodeAsync());
    }

    [Fact]
    public async Task Opening_hours_cannot_shrink_below_doctors_sessions()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (doctorId, _, _, _) = await world.CreateDoctorAsync(dept);
        await world.Management.PutJsonAsync($"{world.Base}/admin/doctors/{doctorId}/schedule",
            new { sessions = new[] { new { day = "Monday", start = "17:00", end = "20:00" } } });

        var hospital = await world.Management.PutJsonAsync($"{world.Base}/admin/settings", new
        {
            openingHours = WeekdayMornings,
            cancellationCutoffMinutes = 120,
            bookingWindowDays = 30,
            minimumNoticeMinutes = 60,
        });
        Assert.Equal("schedules_outside_hours", await hospital.ProblemCodeAsync());

        var department = await world.Management.PutJsonAsync($"{world.Base}/admin/departments/{dept}",
            new { name = "General Medicine", openingHours = WeekdayMornings });
        Assert.Equal("schedules_outside_hours", await department.ProblemCodeAsync());
    }

    [Fact]
    public async Task Only_management_changes_setup_but_all_staff_can_read_it()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, _, _) = await world.SignedInStaffAsync("Doctor");
        var (patient, _, _) = await world.RegisterPatientAsync();
        Assert.Equal(HttpStatusCode.OK, (await doctor.GetAsync($"{world.Base}/admin/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await patient.GetAsync($"{world.Base}/admin/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await doctor.PostJsonAsync($"{world.Base}/admin/departments", new { name = "Mine" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await doctor.PutJsonAsync($"{world.Base}/admin/settings", new { })).StatusCode);
    }
}
