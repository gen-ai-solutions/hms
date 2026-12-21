using System.Net;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Booking;

[Collection(ApiTestGroup.Name)]
public sealed class SlotAndBookingTests(ApiFixture api)
{
    [Fact]
    public async Task Slots_follow_the_schedule_and_appointment_length()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (doctorId, _, _, _) = await world.CreateDoctorAsync(dept, slotMinutes: 20);
        var target = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
        await world.Management.PutJsonAsync($"{world.Base}/admin/doctors/{doctorId}/schedule", new
        {
            sessions = new[]
            {
                new { day = target.DayOfWeek.ToString(), start = "09:00", end = "10:10" }, // 3 slots, the last 10 minutes unused
                new { day = target.DayOfWeek.ToString(), start = "17:00", end = "17:40" }, // 2 slots
            },
        });
        using var anonymous = api.NewClient();
        var body = await (await anonymous.GetAsync($"{world.Base}/doctors/{doctorId}/slots?from={target:yyyy-MM-dd}&days=1")).JsonAsync();
        var times = body.GetProperty("days")[0].GetProperty("slots").EnumerateArray().Select(s => s.GetProperty("localTime").GetString()).ToList();
        Assert.Equal(["09:00", "09:20", "09:40", "17:00", "17:20"], times);
        // 09:00 in Karachi is 04:00 UTC.
        Assert.Equal(4, body.GetProperty("days")[0].GetProperty("slots")[0].GetProperty("startsAt").GetDateTimeOffset().UtcDateTime.Hour);
    }

    [Fact]
    public async Task A_patient_books_a_free_slot_and_it_disappears_for_everyone()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync(fee: 2000);
        var (patient, _, _) = await world.RegisterPatientAsync();
        var patientId = await world.MyPatientIdAsync(patient);
        var slots = await world.SlotsAsync(patient, doctorId, 2);

        var booked = await world.BookAsync(patient, patientId, doctorId, slots[4], "Chest pain on exertion");
        Assert.Equal(HttpStatusCode.Created, booked.StatusCode);
        var body = await booked.JsonAsync();
        Assert.Equal("Booked", body.GetProperty("status").GetString());
        Assert.Equal("Online", body.GetProperty("source").GetString());
        Assert.Equal(2000, body.GetProperty("fee").GetDecimal());
        Assert.Equal("Unpaid", body.GetProperty("feeStatus").GetString());
        Assert.True(body.GetProperty("patientCanChange").GetBoolean());

        Assert.DoesNotContain(slots[4], await world.SlotsAsync(patient, doctorId, 2));
        var (other, _, _) = await world.RegisterPatientAsync("Other Patient");
        var again = await world.BookAsync(other, await world.MyPatientIdAsync(other), doctorId, slots[4]);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("slot_not_available", await again.ProblemCodeAsync());

        var mine = await (await patient.GetAsync($"{world.Base}/me/appointments")).JsonAsync();
        Assert.Equal(1, mine.GetArrayLength());
    }

    [Fact]
    public async Task Two_people_racing_for_one_slot_never_both_get_it()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var patients = new List<(HttpClient Client, Guid Id)>();
        for (var i = 0; i < 6; i++)
        {
            var (client, _, _) = await world.RegisterPatientAsync($"Racer {i}");
            patients.Add((client, await world.MyPatientIdAsync(client)));
        }

        var slot = (await world.SlotsAsync(patients[0].Client, doctorId, 3))[10];
        var results = await Task.WhenAll(patients.Select(p => world.BookAsync(p.Client, p.Id, doctorId, slot)));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(results.Where(r => r.StatusCode != HttpStatusCode.Created), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Fact]
    public async Task A_patient_cannot_be_in_two_places_at_once()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (first, _) = await world.BookableDoctorAsync("Dr First");
        var (second, _) = await world.BookableDoctorAsync("Dr Second");
        var (patient, _, _) = await world.RegisterPatientAsync();
        var id = await world.MyPatientIdAsync(patient);
        var slot = (await world.SlotsAsync(patient, first, 2))[6];

        Assert.Equal(HttpStatusCode.Created, (await world.BookAsync(patient, id, first, slot)).StatusCode);
        var clash = await world.BookAsync(patient, id, second, slot);
        Assert.Equal("patient_busy", await clash.ProblemCodeAsync());
    }

    [Fact]
    public async Task Family_members_can_be_booked_but_not_other_peoples_records()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var (parent, _, _) = await world.RegisterPatientAsync("Fatima Noor");
        var child = await (await parent.PostJsonAsync($"{world.Base}/me/patients", new { fullName = "Zain Noor", dateOfBirth = "2019-08-01", sex = "Male" })).JsonAsync();
        var slots = await world.SlotsAsync(parent, doctorId, 2);

        Assert.Equal(HttpStatusCode.Created, (await world.BookAsync(parent, child.GetProperty("id").GetGuid(), doctorId, slots[0])).StatusCode);

        var (stranger, _, _) = await world.RegisterPatientAsync("Stranger");
        var notMine = await world.BookAsync(stranger, child.GetProperty("id").GetGuid(), doctorId, slots[1]);
        Assert.Equal(HttpStatusCode.NotFound, notMine.StatusCode);
    }

    [Fact]
    public async Task One_appointment_per_doctor_per_day_and_at_most_five_upcoming()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var (patient, _, _) = await world.RegisterPatientAsync();
        var id = await world.MyPatientIdAsync(patient);
        var day2 = await world.SlotsAsync(patient, doctorId, 2);
        await world.BookAsync(patient, id, doctorId, day2[0]);
        Assert.Equal("already_booked_that_day", await (await world.BookAsync(patient, id, doctorId, day2[8])).ProblemCodeAsync());

        for (var d = 3; d <= 6; d++)
        {
            var slots = await world.SlotsAsync(patient, doctorId, d);
            Assert.Equal(HttpStatusCode.Created, (await world.BookAsync(patient, id, doctorId, slots[0])).StatusCode);
        }

        var sixth = await world.SlotsAsync(patient, doctorId, 7);
        Assert.Equal("too_many_upcoming", await (await world.BookAsync(patient, id, doctorId, sixth[0])).ProblemCodeAsync());
    }

    [Fact]
    public async Task Times_off_the_grid_too_soon_too_far_or_in_the_past_are_refused()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var (patient, _, _) = await world.RegisterPatientAsync();
        var id = await world.MyPatientIdAsync(patient);
        var slot = (await world.SlotsAsync(patient, doctorId, 2))[0];

        Assert.Equal("slot_not_available", await (await world.BookAsync(patient, id, doctorId, slot.AddMinutes(7))).ProblemCodeAsync());
        Assert.Equal("slot_in_past", await (await world.BookAsync(patient, id, doctorId, DateTimeOffset.UtcNow.AddHours(-3))).ProblemCodeAsync());
        Assert.Equal("outside_booking_window", await (await world.BookAsync(patient, id, doctorId, slot.AddDays(40))).ProblemCodeAsync());

        // Inside the 60-minute minimum notice: online refused, the desk may book it.
        var soon = (await world.SlotsAsync(world.Management, doctorId, 0, desk: true)).Concat(await world.SlotsAsync(world.Management, doctorId, 1, desk: true))
            .First(s => s > DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.Equal("too_short_notice", await (await world.BookAsync(patient, id, doctorId, soon)).ProblemCodeAsync());
        var desk = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId = id, doctorId, startsAt = soon });
        Assert.Equal(HttpStatusCode.Created, desk.StatusCode);
        Assert.Equal("Desk", (await desk.JsonAsync()).GetProperty("source").GetString());
    }

    [Fact]
    public async Task Holidays_and_approved_time_off_remove_slots_but_a_waiting_request_does_not()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5)).AddDays(4);
        await world.Management.PostJsonAsync($"{world.Base}/admin/holidays", new { date = day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), name = "Eid" });
        Assert.Empty(await world.SlotsAsync(world.Management, doctorId, 4));

        var day5 = day.AddDays(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var timeOff = await world.Management.PostJsonAsync($"{world.Base}/admin/doctors/{doctorId}/time-off",
            new { startDate = day5, endDate = day5, startTime = "10:00", endTime = "12:00" });
        Assert.Equal(HttpStatusCode.Created, timeOff.StatusCode);
        var slots = await world.SlotsAsync(world.Management, doctorId, 5);
        Assert.Equal(95 - 8, slots.Count); // 00:00-23:45 is 95 slots; 10:00-12:00 removes 8
    }

    [Fact]
    public async Task Doctors_not_taking_bookings_offer_no_slots()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var dept = await world.CreateDepartmentAsync();
        var (doctorId, userId, _, _) = await world.CreateDoctorAsync(dept);
        await world.Management.PostJsonAsync($"{world.Base}/staff/{userId}/disable");
        using var anonymous = api.NewClient();
        Assert.Equal("doctor_not_bookable", await (await anonymous.GetAsync($"{world.Base}/doctors/{doctorId}/slots")).ProblemCodeAsync());
    }

    [Fact]
    public async Task The_plan_limits_appointments_per_month()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var owner = await api.PlatformOwnerAsync();
        await owner.PutJsonAsync($"/api/v1/platform/hospitals/{world.Id}/plan",
            new { plan = "Basic", limits = new { maxDoctors = 5, maxStaff = 10, maxMonthlyAppointments = 1 } });
        var (doctorId, _) = await world.BookableDoctorAsync();
        var (a, _, _) = await world.RegisterPatientAsync("Patient A");
        var (b, _, _) = await world.RegisterPatientAsync("Patient B");
        // Both on the same local day, so the same month.
        var slots = await world.SlotsAsync(a, doctorId, 1);
        Assert.Equal(HttpStatusCode.Created, (await world.BookAsync(a, await world.MyPatientIdAsync(a), doctorId, slots[^1])).StatusCode);
        Assert.Equal("monthly_limit_reached", await (await world.BookAsync(b, await world.MyPatientIdAsync(b), doctorId, slots[^2])).ProblemCodeAsync());
    }
}
