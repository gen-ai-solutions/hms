using System.Net;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Doctors;

[Collection(ApiTestGroup.Name)]
public sealed class TimeOffTests(ApiFixture api)
{
    private static string Day(int fromToday) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(fromToday).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public async Task A_doctor_requests_time_off_and_their_manager_approves_it()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (doctor, doctorId) = await world.SignedInDoctorAsync(dept);
        var (manager, managerId, _) = await world.SignedInStaffAsync("Manager");
        await world.Management.PutJsonAsync($"{world.Base}/admin/departments/{dept}/managers", new { userIds = new[] { managerId } });

        var request = await doctor.PostJsonAsync($"{world.Base}/me/doctor/time-off",
            new { startDate = Day(10), endDate = Day(12), reason = "Conference in Lahore" });
        Assert.Equal(HttpStatusCode.Created, request.StatusCode);
        var created = await request.JsonAsync();
        Assert.Equal("Requested", created.GetProperty("status").GetString());
        Assert.True(created.GetProperty("allDay").GetBoolean());
        // Whole days in Karachi: midnight local is 19:00 UTC the day before.
        Assert.Equal(DateTimeOffset.Parse($"{Day(10)}T00:00:00+05:00", System.Globalization.CultureInfo.InvariantCulture),
            created.GetProperty("startsAt").GetDateTimeOffset());
        Assert.Equal(DateTimeOffset.Parse($"{Day(13)}T00:00:00+05:00", System.Globalization.CultureInfo.InvariantCulture),
            created.GetProperty("endsAt").GetDateTimeOffset());

        var pending = await (await manager.GetAsync($"{world.Base}/admin/time-off?status=Requested")).JsonAsync();
        var id = Assert.Single(pending.EnumerateArray()).GetProperty("id").GetGuid();

        var approved = await (await manager.PostJsonAsync($"{world.Base}/admin/time-off/{id}/approve", new { note = "Enjoy" })).JsonAsync();
        Assert.Equal("Approved", approved.GetProperty("status").GetString());
        Assert.Equal("Staff Member", approved.GetProperty("decidedByName").GetString());

        var twice = await manager.PostJsonAsync($"{world.Base}/admin/time-off/{id}/decline");
        Assert.Equal("time_off_already_decided", await twice.ProblemCodeAsync());

        var mine = await (await doctor.GetAsync($"{world.Base}/me/doctor/time-off")).JsonAsync();
        Assert.Equal("Approved", mine[0].GetProperty("status").GetString());
        _ = doctorId;
    }

    [Fact]
    public async Task Overlapping_time_off_is_refused_but_back_to_back_is_fine()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (doctor, _) = await world.SignedInDoctorAsync(dept);
        var url = $"{world.Base}/me/doctor/time-off";

        await doctor.PostJsonAsync(url, new { startDate = Day(5), endDate = Day(6) });
        var overlap = await doctor.PostJsonAsync(url, new { startDate = Day(6), endDate = Day(8) });
        Assert.Equal("time_off_overlaps", await overlap.ProblemCodeAsync());
        var next = await doctor.PostJsonAsync(url, new { startDate = Day(7), endDate = Day(7) });
        Assert.Equal(HttpStatusCode.Created, next.StatusCode);

        // A part of a day.
        var hours = await doctor.PostJsonAsync(url, new { startDate = Day(9), endDate = Day(9), startTime = "14:00", endTime = "16:30" });
        var body = await hours.JsonAsync();
        Assert.False(body.GetProperty("allDay").GetBoolean());
        Assert.Equal(150, (body.GetProperty("endsAt").GetDateTimeOffset() - body.GetProperty("startsAt").GetDateTimeOffset()).TotalMinutes);
    }

    [Theory]
    [InlineData(5, 4, null, null, "endDate")]
    [InlineData(5, 5, "14:00", null, "endTime")]
    [InlineData(5, 5, "16:00", "14:00", "endDate")]
    [InlineData(-10, -5, null, null, "endDate")]
    [InlineData(1, 400, null, null, "endDate")]
    public async Task Bad_time_off_is_explained(int from, int to, string? startTime, string? endTime, string field)
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (doctor, _) = await world.SignedInDoctorAsync(dept);
        var response = await doctor.PostJsonAsync($"{world.Base}/me/doctor/time-off",
            new { startDate = Day(from), endDate = Day(to), startTime, endTime });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty(field, out _), (await response.JsonAsync()).ToString());
    }

    [Fact]
    public async Task Time_off_entered_by_management_is_approved_at_once_and_can_be_cancelled()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (doctor, doctorId) = await world.SignedInDoctorAsync(dept);

        var added = await (await world.Management.PostJsonAsync($"{world.Base}/admin/doctors/{doctorId}/time-off",
            new { startDate = Day(3), endDate = Day(3), reason = "Sick" })).JsonAsync();
        Assert.Equal("Approved", added.GetProperty("status").GetString());

        var id = added.GetProperty("id").GetGuid();
        var cancelled = await (await doctor.PostJsonAsync($"{world.Base}/me/doctor/time-off/{id}/cancel")).JsonAsync();
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        var again = await doctor.PostJsonAsync($"{world.Base}/me/doctor/time-off/{id}/cancel");
        Assert.Equal("time_off_closed", await again.ProblemCodeAsync());
    }

    [Fact]
    public async Task Managers_decide_only_for_their_departments_and_doctors_only_their_own()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var mine = await world.CreateDepartmentAsync("Mine");
        var other = await world.CreateDepartmentAsync("Other");
        var (otherDoctor, _) = await world.SignedInDoctorAsync(other, "Dr Other");
        var (myDoctor, _) = await world.SignedInDoctorAsync(mine, "Dr Mine");
        var (manager, managerId, _) = await world.SignedInStaffAsync("Manager");
        await world.Management.PutJsonAsync($"{world.Base}/admin/departments/{mine}/managers", new { userIds = new[] { managerId } });

        var request = await (await otherDoctor.PostJsonAsync($"{world.Base}/me/doctor/time-off", new { startDate = Day(4), endDate = Day(4) })).JsonAsync();
        var id = request.GetProperty("id").GetGuid();

        Assert.Empty((await (await manager.GetAsync($"{world.Base}/admin/time-off")).JsonAsync()).EnumerateArray());
        Assert.Equal("not_your_department", await (await manager.PostJsonAsync($"{world.Base}/admin/time-off/{id}/approve")).ProblemCodeAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await myDoctor.PostJsonAsync($"{world.Base}/me/doctor/time-off/{id}/cancel")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await myDoctor.GetAsync($"{world.Base}/admin/time-off")).StatusCode);

        // Management can decide anything.
        Assert.Equal(HttpStatusCode.OK, (await world.Management.PostJsonAsync($"{world.Base}/admin/time-off/{id}/decline", new { note = "Clinic full" })).StatusCode);
    }

    [Fact]
    public async Task A_doctor_account_without_a_profile_is_told_so()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, _, _) = await world.SignedInStaffAsync("Doctor");
        Assert.Equal("no_doctor_profile", await (await doctor.GetAsync($"{world.Base}/me/doctor")).ProblemCodeAsync());
    }
}
