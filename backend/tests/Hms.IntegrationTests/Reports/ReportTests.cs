using System.Globalization;
using System.Net;
using System.Text.Json;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Reports;

[Collection(ApiTestGroup.Name)]
public sealed class ReportTests(ApiFixture api)
{
    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Desk bookings for today's free slots. Skips the test close to midnight in Karachi.</summary>
    private static async Task<List<Guid>> BookTodayAsync(HospitalWorld world, Guid doctorId, int count)
    {
        var slots = await world.SlotsAsync(world.Management, doctorId, 0, desk: true);
        Assert.SkipWhen(slots.Count < count, "Too close to midnight in the hospital's time zone for today's slots.");
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
        {
            var patientId = await world.DeskPatientAsync($"Report Patient {i + 1}");
            var response = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId, doctorId, startsAt = slots[i] });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            ids.Add((await response.JsonAsync()).GetProperty("id").GetGuid());
        }

        return ids;
    }

    private static int Int(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    /// <summary>
    /// A day in clinic: department A has three bookings (one seen and paid in cash, one waiting,
    /// one still to come); department B has one booking that was cancelled.
    /// </summary>
    private static async Task<(HttpClient Doctor, Guid DepartmentA, Guid DepartmentB)> ClinicDayAsync(HospitalWorld world)
    {
        var (doctor, doctorA, deptA) = await world.BookableSignedInDoctorAsync("Dr Report One", fee: 2000);
        var (doctorB, deptB) = await world.BookableDoctorAsync("Dr Report Two", fee: 1000);
        var a = await BookTodayAsync(world, doctorA, 3);
        var b = await BookTodayAsync(world, doctorB, 1);

        Assert.Equal(HttpStatusCode.OK, (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{a[0]}/check-in", new { payWith = "Cash" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{a[1]}/check-in")).StatusCode);
        var called = await (await doctor.PostJsonAsync($"{world.Base}/me/doctor/queue/next")).JsonAsync();
        Assert.Equal(a[0], called.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.OK, (await doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{a[0]}/complete")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{b[0]}/cancel", new { reason = "Patient called" })).StatusCode);
        return (doctor, deptA, deptB);
    }

    [Fact]
    public async Task Management_sees_counts_waiting_times_and_money_for_the_whole_hospital()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, deptA, deptB) = await ClinicDayAsync(world);
        var today = Iso(HospitalWorld.Today);

        var report = await (await world.Management.GetAsync($"{world.Base}/reports/overview?from={today}&to={today}")).JsonAsync();
        var totals = report.GetProperty("totals");
        Assert.Equal((4, 1, 1, 1, 1), (Int(totals, "total"), Int(totals, "completed"), Int(totals, "checkedIn"), Int(totals, "booked"), Int(totals, "cancelled")));
        Assert.Equal(4, Int(totals, "desk"));
        // No-show rate is over appointments that were due (seen or missed): one seen, none missed.
        Assert.Equal(0m, totals.GetProperty("noShowRate").GetDecimal());
        Assert.Equal(0.25m, totals.GetProperty("cancellationRate").GetDecimal());
        Assert.Equal(4, Int(report, "uniquePatients"));
        Assert.Equal(4, Int(report, "newPatients"));

        var departments = report.GetProperty("byDepartment").EnumerateArray().ToDictionary(d => d.GetProperty("departmentId").GetGuid());
        Assert.Equal(3, Int(departments[deptA].GetProperty("counts"), "total"));
        Assert.Equal(1, Int(departments[deptB].GetProperty("counts"), "cancelled"));
        Assert.Single(report.GetProperty("byDay").EnumerateArray());

        var doctors = report.GetProperty("byDoctor").EnumerateArray().ToList();
        Assert.Equal("Dr Report One", doctors[0].GetProperty("doctor").GetString());
        Assert.Equal(JsonValueKind.Number, doctors[0].GetProperty("averageWaitMinutes").ValueKind);

        var fees = report.GetProperty("fees");
        Assert.Equal(2000m, fees.GetProperty("collected").GetDecimal());
        var cash = Assert.Single(fees.GetProperty("byMethod").EnumerateArray());
        Assert.Equal(("Cash", 1), (cash.GetProperty("method").GetString(), Int(cash, "count")));
        Assert.Equal(0, Int(fees, "unpaidCount")); // the waiting patient has not been seen yet, so nothing is owed

        // Reports carry no clinical words: nothing about diagnoses, notes or prescriptions.
        var text = report.GetRawText();
        Assert.DoesNotContain("diagnos", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("note", text, StringComparison.OrdinalIgnoreCase);

        var day = await (await world.Management.GetAsync($"{world.Base}/reports/today")).JsonAsync();
        Assert.Equal((1, 1, 1), (Int(day, "waiting"), Int(day, "seen"), Int(day, "stillToArrive")));
        Assert.Equal(7, day.GetProperty("weekAhead").GetArrayLength());
        var one = day.GetProperty("doctors").EnumerateArray().Single(d => d.GetProperty("doctor").GetString() == "Dr Report One");
        Assert.Equal(JsonValueKind.Number, one.GetProperty("longestWaitingMinutes").ValueKind);
    }

    [Fact]
    public async Task A_manager_sees_only_their_departments()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, deptA, deptB) = await ClinicDayAsync(world);
        var (manager, managerId, _) = await world.SignedInStaffAsync("Manager", "Mina Manager");
        await world.Management.PutJsonAsync($"{world.Base}/admin/departments/{deptA}/managers", new { userIds = new[] { managerId } });

        var mine = await (await manager.GetAsync($"{world.Base}/reports/overview")).JsonAsync();
        Assert.Equal(3, Int(mine.GetProperty("totals"), "total"));
        Assert.Equal(deptA, Assert.Single(mine.GetProperty("byDepartment").EnumerateArray()).GetProperty("departmentId").GetGuid());
        Assert.Equal(3, Int(mine, "newPatients"));

        var theirs = await manager.GetAsync($"{world.Base}/reports/overview?departmentId={deptB}");
        Assert.Equal(HttpStatusCode.Forbidden, theirs.StatusCode);
        Assert.Equal("not_your_department", await theirs.ProblemCodeAsync());

        var today = await (await manager.GetAsync($"{world.Base}/reports/today")).JsonAsync();
        Assert.Single(today.GetProperty("doctors").EnumerateArray());

        // Management can narrow to one department too.
        var narrowed = await (await world.Management.GetAsync($"{world.Base}/reports/overview?departmentId={deptB}")).JsonAsync();
        Assert.Equal(1, Int(narrowed.GetProperty("totals"), "total"));
    }

    [Fact]
    public async Task The_period_must_run_forwards_and_stay_within_a_year()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var backwards = await world.Management.GetAsync($"{world.Base}/reports/overview?from=2026-05-02&to=2026-05-01");
        Assert.Equal(HttpStatusCode.BadRequest, backwards.StatusCode);
        var tooLong = await world.Management.GetAsync($"{world.Base}/reports/overview?from=2025-01-01&to=2026-05-01");
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        var empty = await (await world.Management.GetAsync($"{world.Base}/reports/overview?from=2026-02-01&to=2026-02-28")).JsonAsync();
        Assert.Equal(28, empty.GetProperty("byDay").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("totals").GetProperty("noShowRate").ValueKind);
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("averageWaitMinutes").ValueKind);
    }

    [Fact]
    public async Task The_csv_export_has_a_row_per_doctor_and_day_and_is_logged()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        await ClinicDayAsync(world);

        var response = await world.Management.GetAsync($"{world.Base}/reports/overview.csv");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        var lines = (await response.Content.ReadAsStringAsync()).TrimStart('\uFEFF').Trim().Split('\n');
        Assert.StartsWith("date,department,doctor,appointments", lines[0], StringComparison.Ordinal);
        Assert.Equal(3, lines.Length);
        Assert.Contains(lines, l => l.Contains("\"Dr Report One\",3,1,0,0,0,", StringComparison.Ordinal) && l.EndsWith(",2000", StringComparison.Ordinal));

        var log = await (await world.Management.GetAsync($"{world.Base}/audit?entityType=Report&action=Export")).JsonAsync();
        Assert.Single(log.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task The_platform_owner_sees_usage_against_each_plan_and_who_is_near_a_limit()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var owner = await api.PlatformOwnerAsync();
        await owner.PutJsonAsync($"/api/v1/platform/hospitals/{world.Id}/plan",
            new { plan = "Basic", limits = new { maxDoctors = 5, maxStaff = 10, maxMonthlyAppointments = 4 } });
        await ClinicDayAsync(world);

        var report = await (await owner.GetAsync("/api/v1/platform/reports/overview")).JsonAsync();
        var row = report.GetProperty("byHospital").EnumerateArray().Single(h => h.GetProperty("hospitalId").GetGuid() == world.Id);
        // Three live appointments count against the plan (the cancelled one gave its place back).
        Assert.Equal((3, 4, 4), (Int(row, "appointmentsThisMonth"), Int(row, "maxMonthlyAppointments"), Int(row, "patients")));
        Assert.Equal(0.75m, row.GetProperty("monthlyUsage").GetDecimal());
        Assert.Equal((3, 2), (Int(row, "activeStaff"), Int(row, "activeDoctors")));
        Assert.Equal(JsonValueKind.String, row.GetProperty("lastLoginAt").ValueKind);
        Assert.DoesNotContain(report.GetProperty("nearLimits").EnumerateArray(), h => h.GetProperty("hospitalId").GetGuid() == world.Id);

        // One more booking takes it to 100% of the month.
        var (doctorId, _) = await world.BookableDoctorAsync("Dr Report Three");
        await BookTodayAsync(world, doctorId, 1);
        report = await (await owner.GetAsync("/api/v1/platform/reports/overview")).JsonAsync();
        Assert.Contains(report.GetProperty("nearLimits").EnumerateArray(), h => h.GetProperty("hospitalId").GetGuid() == world.Id);

        // Nothing about a patient reaches the platform owner: no names, only counts.
        Assert.DoesNotContain("Report Patient", report.GetRawText(), StringComparison.Ordinal);
    }
}
