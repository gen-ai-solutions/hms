using System.Net;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Booking;

[Collection(ApiTestGroup.Name)]
public sealed class ChangesAndDeskTests(ApiFixture api)
{
    private static string Day(int ahead) =>
        DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5)).AddDays(ahead).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public async Task Cancelling_frees_the_slot_and_moves_the_appointment_to_past()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var (patient, _, _) = await world.RegisterPatientAsync();
        var id = await world.MyPatientIdAsync(patient);
        var slot = (await world.SlotsAsync(patient, doctorId, 2))[3];
        var appointment = await (await world.BookAsync(patient, id, doctorId, slot)).JsonAsync();

        var cancelled = await (await patient.PostJsonAsync($"{world.Base}/me/appointments/{appointment.GetProperty("id").GetGuid()}/cancel",
            new { reason = "Feeling better" })).JsonAsync();
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        Assert.Contains(slot, await world.SlotsAsync(patient, doctorId, 2));
        Assert.Equal(0, (await (await patient.GetAsync($"{world.Base}/me/appointments")).JsonAsync()).GetArrayLength());
        Assert.Equal(1, (await (await patient.GetAsync($"{world.Base}/me/appointments?scope=past")).JsonAsync()).GetArrayLength());

        // Booking the freed slot works again (the database constraint ignores cancelled ones).
        Assert.Equal(HttpStatusCode.Created, (await world.BookAsync(patient, id, doctorId, slot)).StatusCode);
    }

    [Fact]
    public async Task Rescheduling_moves_the_appointment_and_frees_the_old_time()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var (patient, _, _) = await world.RegisterPatientAsync();
        var id = await world.MyPatientIdAsync(patient);
        var slots = await world.SlotsAsync(patient, doctorId, 3);
        var appointmentId = (await (await world.BookAsync(patient, id, doctorId, slots[0])).JsonAsync()).GetProperty("id").GetGuid();

        var moved = await (await patient.PostJsonAsync($"{world.Base}/me/appointments/{appointmentId}/reschedule", new { startsAt = slots[5] })).JsonAsync();
        Assert.Equal(slots[5], moved.GetProperty("startsAt").GetDateTimeOffset());
        Assert.Equal(1, moved.GetProperty("rescheduleCount").GetInt32());
        var now = await world.SlotsAsync(patient, doctorId, 3);
        Assert.Contains(slots[0], now);
        Assert.DoesNotContain(slots[5], now);

        // Moving to another day works too; to a taken time does not.
        var (other, _, _) = await world.RegisterPatientAsync("Other");
        var takenSlot = (await world.SlotsAsync(other, doctorId, 4))[0];
        await world.BookAsync(other, await world.MyPatientIdAsync(other), doctorId, takenSlot);
        var clash = await patient.PostJsonAsync($"{world.Base}/me/appointments/{appointmentId}/reschedule", new { startsAt = takenSlot });
        Assert.Equal("slot_not_available", await clash.ProblemCodeAsync());
    }

    [Fact]
    public async Task Patients_cannot_change_an_appointment_after_the_cutoff_but_the_desk_can()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var (patient, _, _) = await world.RegisterPatientAsync();
        var id = await world.MyPatientIdAsync(patient);
        var soon = (await world.SlotsAsync(world.Management, doctorId, 0, desk: true)).Concat(await world.SlotsAsync(world.Management, doctorId, 1, desk: true))
            .First(s => s > DateTimeOffset.UtcNow.AddMinutes(5));
        var appointment = await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId = id, doctorId, startsAt = soon })).JsonAsync();
        var appointmentId = appointment.GetProperty("id").GetGuid();

        var listed = await (await patient.GetAsync($"{world.Base}/me/appointments")).JsonAsync();
        Assert.False(listed[0].GetProperty("patientCanChange").GetBoolean());
        Assert.Equal("too_late_to_change", await (await patient.PostJsonAsync($"{world.Base}/me/appointments/{appointmentId}/cancel")).ProblemCodeAsync());

        var noReason = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{appointmentId}/cancel", new { reason = "" });
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        var cancelled = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{appointmentId}/cancel", new { reason = "Patient called" });
        Assert.Equal("Patient called", (await cancelled.JsonAsync()).GetProperty("cancellationReason").GetString());
        var twice = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{appointmentId}/cancel", new { reason = "Again" });
        Assert.Equal("invalid_status_change", await twice.ProblemCodeAsync());
    }

    [Fact]
    public async Task The_desk_registers_a_walk_in_patient_finds_them_and_books_for_them()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (manager, _, _) = await world.SignedInStaffAsync("Manager");
        var (doctorId, _) = await world.BookableDoctorAsync();

        var registered = await manager.PostJsonAsync($"{world.Base}/desk/patients",
            new { fullName = "Rashid Mahmood", phone = "0321-5550123", dateOfBirth = "1950-02-14", sex = "Male" });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var patient = await registered.JsonAsync();
        Assert.False(patient.GetProperty("isAccountHolder").GetBoolean());
        var patientId = patient.GetProperty("id").GetGuid();

        var duplicate = await manager.PostJsonAsync($"{world.Base}/desk/patients",
            new { fullName = "rashid mahmood", phone = "+923215550123", dateOfBirth = "1950-02-14", sex = "Male" });
        Assert.Equal("patient_exists", await duplicate.ProblemCodeAsync());

        foreach (var search in new[] { "rashid", "0321 5550123", "+923215550123", patient.GetProperty("medicalRecordNumber").GetString()! })
        {
            var found = await (await manager.GetAsync($"{world.Base}/desk/patients?search={Uri.EscapeDataString(search)}")).JsonAsync();
            Assert.Contains(found.EnumerateArray(), p => p.GetProperty("id").GetGuid() == patientId);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync($"{world.Base}/desk/patients?search=ab")).StatusCode);

        var slot = (await world.SlotsAsync(manager, doctorId, 1, desk: true))[2];
        var booked = await manager.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId, doctorId, startsAt = slot, reason = "Follow-up" });
        Assert.Equal(HttpStatusCode.Created, booked.StatusCode);

        var day = await (await manager.GetAsync($"{world.Base}/desk/appointments?date={Day(1)}")).JsonAsync();
        var item = Assert.Single(day.EnumerateArray());
        Assert.Equal("Rashid Mahmood", item.GetProperty("patient").GetProperty("fullName").GetString());

        var history = await (await manager.GetAsync($"{world.Base}/desk/patients/{patientId}/appointments")).JsonAsync();
        Assert.Equal(1, history.GetArrayLength());

        // Viewing the record at the desk is audited.
        await manager.GetAsync($"{world.Base}/desk/patients/{patientId}");
        var log = await (await world.Management.GetAsync($"{world.Base}/audit?entityType=Patient&entityId={patientId}&action=View")).JsonAsync();
        Assert.Equal(1, log.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Approved_time_off_and_new_holidays_flag_booked_appointments_for_the_desk()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var (patient, _, _) = await world.RegisterPatientAsync();
        var id = await world.MyPatientIdAsync(patient);
        var (second, _) = await world.BookableDoctorAsync("Dr Second");
        await world.BookAsync(patient, id, doctorId, (await world.SlotsAsync(patient, doctorId, 3))[0]);
        await world.BookAsync(patient, id, second, (await world.SlotsAsync(patient, second, 4))[20]);

        Assert.Empty((await (await world.Management.GetAsync($"{world.Base}/desk/attention")).JsonAsync()).EnumerateArray());

        await world.Management.PostJsonAsync($"{world.Base}/admin/doctors/{doctorId}/time-off", new { startDate = Day(3), endDate = Day(3) });
        await world.Management.PostJsonAsync($"{world.Base}/admin/holidays", new { date = Day(4), name = "Iqbal Day" });

        var attention = await (await world.Management.GetAsync($"{world.Base}/desk/attention")).JsonAsync();
        var problems = attention.EnumerateArray().Select(a => a.GetProperty("problem").GetString()).ToList();
        Assert.Equal(2, problems.Count);
        Assert.Contains("The doctor is on approved time off.", problems);
        Assert.Contains("The hospital is closed for Iqbal Day.", problems);
    }

    [Fact]
    public async Task The_desk_resets_a_patients_password_in_person()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (patient, phone, _) = await world.RegisterPatientAsync();
        var id = await world.MyPatientIdAsync(patient);
        var reset = await (await world.Management.PostJsonAsync($"{world.Base}/desk/patients/{id}/reset-password")).JsonAsync();
        var temporary = reset.GetProperty("temporaryPassword").GetString()!;

        Assert.Equal(HttpStatusCode.Unauthorized, (await patient.GetAsync($"{world.Base}/auth/me")).StatusCode);
        using var again = world.NewClient();
        var login = await (await world.LoginAsync(again, phone, temporary)).JsonAsync();
        Assert.True(login.GetProperty("mustChangePassword").GetBoolean());

        var walkIn = await (await world.Management.PostJsonAsync($"{world.Base}/desk/patients",
            new { fullName = "No Account", phone = HospitalWorld.NewPhone(), dateOfBirth = "1980-01-01", sex = "Female" })).JsonAsync();
        var none = await world.Management.PostJsonAsync($"{world.Base}/desk/patients/{walkIn.GetProperty("id").GetGuid()}/reset-password");
        Assert.Equal("no_patient_account", await none.ProblemCodeAsync());
    }

    [Fact]
    public async Task The_desk_gives_a_walk_in_online_access_once_and_their_bookings_follow()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var phone = HospitalWorld.NewPhone();
        var walkIn = await (await world.Management.PostJsonAsync($"{world.Base}/desk/patients",
            new { fullName = "Nadia Iqbal", phone, dateOfBirth = "1985-06-01", sex = "Female" })).JsonAsync();
        var id = walkIn.GetProperty("id").GetGuid();
        Assert.False(walkIn.GetProperty("hasLogin").GetBoolean());
        var slot = (await world.SlotsAsync(world.Management, doctorId, 1, desk: true))[0];
        await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId = id, doctorId, startsAt = slot });

        var access = await world.Management.PostJsonAsync($"{world.Base}/desk/patients/{id}/online-access");
        Assert.Equal(HttpStatusCode.OK, access.StatusCode);
        var temporary = (await access.JsonAsync()).GetProperty("temporaryPassword").GetString()!;

        // Same record, same MRN, and the appointment the desk booked is there.
        using var patient = world.NewClient();
        var login = await (await world.LoginAsync(patient, phone, temporary)).JsonAsync();
        Assert.True(login.GetProperty("mustChangePassword").GetBoolean());
        await patient.PostJsonAsync($"{world.Base}/auth/change-password", new { currentPassword = temporary, newPassword = "Clinic-visit-2027" });
        var mine = await (await patient.GetAsync($"{world.Base}/me/patients")).JsonAsync();
        var record = Assert.Single(mine.EnumerateArray());
        Assert.Equal(walkIn.GetProperty("medicalRecordNumber").GetString(), record.GetProperty("medicalRecordNumber").GetString());
        var appointments = await (await patient.GetAsync($"{world.Base}/me/appointments")).JsonAsync();
        Assert.Single(appointments.EnumerateArray());

        // Only once; and never for a record that is already part of an account.
        Assert.Equal("patient_has_login", await (await world.Management.PostJsonAsync($"{world.Base}/desk/patients/{id}/online-access")).ProblemCodeAsync());
        var family = await (await patient.PostJsonAsync($"{world.Base}/me/patients",
            new { fullName = "Zara Iqbal", dateOfBirth = "2015-03-03", sex = "Female" })).JsonAsync();
        Assert.Equal("patient_has_login", await (await world.Management.PostJsonAsync(
            $"{world.Base}/desk/patients/{family.GetProperty("id").GetGuid()}/online-access")).ProblemCodeAsync());

        // A phone number that already has a login is refused, not merged.
        var (_, takenPhone, _) = await world.RegisterPatientAsync();
        var other = await (await world.Management.PostJsonAsync($"{world.Base}/desk/patients",
            new { fullName = "Someone Else", phone = takenPhone, dateOfBirth = "1970-01-01", sex = "Male" })).JsonAsync();
        Assert.Equal("phone_registered", await (await world.Management.PostJsonAsync(
            $"{world.Base}/desk/patients/{other.GetProperty("id").GetGuid()}/online-access")).ProblemCodeAsync());
    }

    [Fact]
    public async Task Doctors_and_patients_cannot_use_the_desk()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, _, _) = await world.SignedInStaffAsync("Doctor");
        var (patient, _, _) = await world.RegisterPatientAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await doctor.GetAsync($"{world.Base}/desk/appointments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await patient.GetAsync($"{world.Base}/desk/patients?search=abc")).StatusCode);
    }
}
