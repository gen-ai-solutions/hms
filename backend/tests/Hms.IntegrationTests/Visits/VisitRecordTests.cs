using System.Globalization;
using System.Net;
using System.Text.Json;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Visits;

[Collection(ApiTestGroup.Name)]
public sealed class VisitRecordTests(ApiFixture api)
{
    internal const string Notes = "Crackles at the right base. Likely early pneumonia.";

    private sealed record Seen(HttpClient Doctor, Guid DoctorId, HttpClient Patient, Guid PatientId, Guid AppointmentId);

    /// <summary>A registered patient, booked today at the desk, checked in and called by a signed-in doctor.</summary>
    private static async Task<Seen> SeenTodayAsync(HospitalWorld world, (HttpClient Client, Guid DoctorId, Guid DepartmentId)? doctor = null,
        object? allergies = null)
    {
        var (doctorClient, doctorId, _) = doctor ?? await world.BookableSignedInDoctorAsync("Dr Visit Writer");
        var (patient, phone, _) = await world.RegisterPatientAsync("Sana Visit");
        var patientId = await world.MyPatientIdAsync(patient);
        if (allergies is not null)
        {
            var updated = await patient.PutJsonAsync($"{world.Base}/me/patients/{patientId}", new
            {
                fullName = "Sana Visit",
                phone,
                dateOfBirth = "1990-04-01",
                sex = "Female",
                allergies,
                noKnownAllergies = false,
            });
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        }

        var slots = await world.SlotsAsync(world.Management, doctorId, 0, desk: true);
        Assert.SkipWhen(slots.Count == 0, "Too close to midnight in Karachi for today's slots.");
        var booked = await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId, doctorId, startsAt = slots[0] })).JsonAsync();
        var appointmentId = booked.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{appointmentId}/check-in")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await doctorClient.PostJsonAsync($"{world.Base}/me/doctor/appointments/{appointmentId}/start")).StatusCode);
        return new Seen(doctorClient, doctorId, patient, patientId, appointmentId);
    }

    private static object Draft(object[]? prescription = null, string? followUp = null) => new
    {
        vitals = new { temperatureC = 38.4, pulsePerMinute = 96, systolicMmHg = 124, diastolicMmHg = 82, oxygenSaturationPercent = 95, weightKg = 62, heightCm = 160 },
        chiefComplaint = "Cough and fever for five days",
        clinicalNotes = Notes,
        diagnoses = new[] { new { description = "Community-acquired pneumonia", code = "j18.9" } },
        prescription = prescription ?? [new { medicine = "Azithromycin 500 mg", dose = "1 tablet", frequency = "once a day", durationDays = 3 }],
        adviceToPatient = "Drink plenty of fluids. Come back if breathing gets worse.",
        followUpDate = followUp,
        followUpNote = followUp is null ? null : "Recheck chest",
    };

    private static string Url(HospitalWorld world, Guid appointmentId, string suffix = "") =>
        $"{world.Base}/me/doctor/appointments/{appointmentId}/visit{suffix}";

    [Fact]
    public async Task The_doctor_writes_and_signs_and_the_patient_reads_a_summary_without_the_notes()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var seen = await SeenTodayAsync(world);

        var workspace = await (await seen.Doctor.GetAsync(Url(world, seen.AppointmentId))).JsonAsync();
        Assert.Equal(JsonValueKind.Null, workspace.GetProperty("visit").ValueKind);
        Assert.True(workspace.GetProperty("canWrite").GetBoolean());
        Assert.Equal("Sana Visit", workspace.GetProperty("patient").GetProperty("fullName").GetString());

        var saved = await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), Draft());
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var draft = await saved.JsonAsync();
        Assert.Equal(("Draft", "J18.9"), (draft.GetProperty("status").GetString(), draft.GetProperty("diagnoses")[0].GetProperty("code").GetString()));
        Assert.Equal(24.2m, draft.GetProperty("bodyMassIndex").GetDecimal());

        // A draft is the doctor's work in progress: the patient does not see it yet.
        Assert.Empty((await (await seen.Patient.GetAsync($"{world.Base}/me/visits")).JsonAsync()).EnumerateArray());

        var signed = await (await seen.Doctor.PostJsonAsync(Url(world, seen.AppointmentId, "/sign"))).JsonAsync();
        Assert.Equal("Final", signed.GetProperty("status").GetString());
        await seen.Doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{seen.AppointmentId}/complete");

        var mine = await (await seen.Patient.GetAsync($"{world.Base}/me/visits")).JsonAsync();
        var summary = Assert.Single(mine.EnumerateArray());
        var text = summary.GetRawText();
        Assert.DoesNotContain("Crackles", text, StringComparison.Ordinal);
        Assert.False(summary.TryGetProperty("clinicalNotes", out _));
        Assert.Equal("Azithromycin 500 mg", summary.GetProperty("prescription")[0].GetProperty("medicine").GetString());
        Assert.Equal("Dr Visit Writer", summary.GetProperty("doctorName").GetString());
        var one = await seen.Patient.GetAsync($"{world.Base}/me/visits/{summary.GetProperty("id").GetGuid()}");
        Assert.Equal(HttpStatusCode.OK, one.StatusCode);
    }

    [Fact]
    public async Task A_signed_visit_is_final_and_changes_only_by_addendum()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var seen = await SeenTodayAsync(world);
        await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), Draft());
        await seen.Doctor.PostJsonAsync(Url(world, seen.AppointmentId, "/sign"));

        Assert.Equal("visit_signed", await (await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), Draft())).ProblemCodeAsync());
        var added = await (await seen.Doctor.PostJsonAsync(Url(world, seen.AppointmentId, "/addenda"), new { text = "Chest X-ray confirms right lower lobe consolidation." })).JsonAsync();
        var addendum = Assert.Single(added.GetProperty("addenda").EnumerateArray());
        Assert.Equal("Dr Visit Writer", addendum.GetProperty("byName").GetString());

        var summary = (await (await seen.Patient.GetAsync($"{world.Base}/me/visits")).JsonAsync())[0];
        Assert.Contains("Chest X-ray confirms", summary.GetProperty("addenda")[0].GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Visits_are_written_only_after_the_patient_is_called_and_only_by_their_doctor()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, doctorId, _) = await world.BookableSignedInDoctorAsync("Dr Own");
        var patientId = await world.DeskPatientAsync();
        var slots = await world.SlotsAsync(world.Management, doctorId, 0, desk: true);
        Assert.SkipWhen(slots.Count == 0, "Too close to midnight in Karachi.");
        var appointment = (await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId, doctorId, startsAt = slots[0] })).JsonAsync()).GetProperty("id").GetGuid();
        await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{appointment}/check-in");

        Assert.Equal("visit_not_open", await (await doctor.PutJsonAsync(Url(world, appointment), Draft())).ProblemCodeAsync());
        Assert.False((await (await doctor.GetAsync(Url(world, appointment))).JsonAsync()).GetProperty("canWrite").GetBoolean());

        var (other, _, _) = await world.BookableSignedInDoctorAsync("Dr Other");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Url(world, appointment))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{world.Base}/me/doctor/patients/{patientId}/history")).StatusCode);
    }

    [Fact]
    public async Task A_medicine_matching_a_recorded_allergy_needs_a_reason_which_is_kept()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var seen = await SeenTodayAsync(world, allergies: new[] { new { code = "penicillins", severity = "Severe" } });
        var amoxicillin = new object[] { new { medicine = "Amoxicillin 500 mg", dose = "1 capsule", frequency = "three times a day", durationDays = 5 } };

        var refused = await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), Draft(amoxicillin));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var problem = await refused.JsonAsync();
        Assert.Equal("allergy_warning", problem.GetProperty("code").GetString());
        Assert.Contains("Penicillins", problem.GetProperty("errors").GetProperty("prescription[0].allergyOverrideReason")[0].GetString(), StringComparison.Ordinal);

        var overridden = new object[] { new { medicine = "Amoxicillin 500 mg", dose = "1 capsule", frequency = "three times a day", durationDays = 5,
            allergyOverrideReason = "Rash only as a child; tolerated amoxicillin in 2025" } };
        var saved = await (await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), Draft(overridden))).JsonAsync();
        Assert.StartsWith("Rash only", saved.GetProperty("prescription")[0].GetProperty("allergyOverrideReason").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Wrong_entries_are_explained_field_by_field()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var seen = await SeenTodayAsync(world);
        var bad = await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), new
        {
            vitals = new { temperatureC = 384, systolicMmHg = 120 },
            diagnoses = new[] { new { description = "Something", code = "18.9" } },
            prescription = new[] { new { medicine = "Paracetamol", dose = "", frequency = "twice a day", durationDays = 0 } },
            followUpDate = HospitalWorld.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var fields = (await bad.JsonAsync()).GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
        Assert.Contains("diagnoses[0].code", fields);

        // Each check reports its own field once the others are fixed.
        var vitals = await (await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), new
        {
            vitals = new { temperatureC = 384, systolicMmHg = 120 },
            followUpDate = HospitalWorld.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        })).JsonAsync();
        var vitalFields = vitals.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
        Assert.Contains("vitals.TemperatureC", vitalFields);
        Assert.Contains("vitals.diastolicMmHg", vitalFields);

        var prescription = await (await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), new
        {
            prescription = new[] { new { medicine = "Paracetamol", dose = "", frequency = "twice a day", durationDays = 0 } },
        })).JsonAsync();
        var lineFields = prescription.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
        Assert.Equal(["prescription[0].dose", "prescription[0].durationDays"], lineFields.Order());

        Assert.Equal("visit_incomplete", await (await seen.Doctor.PostJsonAsync(Url(world, seen.AppointmentId, "/sign"))).ProblemCodeAsync());
    }

    [Fact]
    public async Task A_treating_doctor_sees_the_whole_signed_history_and_each_look_is_logged()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var first = await world.BookableSignedInDoctorAsync("Dr First");
        var seen = await SeenTodayAsync(world, first);
        await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), Draft());
        await seen.Doctor.PostJsonAsync(Url(world, seen.AppointmentId, "/sign"));
        await seen.Doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{seen.AppointmentId}/complete");

        // A second doctor sees the patient later the same day: they see the first doctor's signed visit.
        var (second, secondId, _) = await world.BookableSignedInDoctorAsync("Dr Second");
        var slots = await world.SlotsAsync(world.Management, secondId, 0, desk: true);
        Assert.SkipWhen(slots.Count == 0, "Too close to midnight in Karachi.");
        var booked = (await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments",
            new { patientId = seen.PatientId, doctorId = secondId, startsAt = slots[^1] })).JsonAsync()).GetProperty("id").GetGuid();
        await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{booked}/check-in");
        await second.PostJsonAsync($"{world.Base}/me/doctor/appointments/{booked}/start");
        await second.PutJsonAsync(Url(world, booked), Draft()); // a draft of their own, not signed

        var history = await (await second.GetAsync($"{world.Base}/me/doctor/patients/{seen.PatientId}/history")).JsonAsync();
        var visits = history.GetProperty("visits").EnumerateArray().ToList();
        Assert.Equal(2, visits.Count);
        Assert.Contains(visits, v => v.GetProperty("doctorName").GetString() == "Dr First" && v.GetProperty("clinicalNotes").GetString() == Notes);

        // The first doctor does not see the second doctor's unsigned draft.
        var firstView = await (await seen.Doctor.GetAsync($"{world.Base}/me/doctor/patients/{seen.PatientId}/history")).JsonAsync();
        Assert.Single(firstView.GetProperty("visits").EnumerateArray());

        var log = await (await world.Management.GetAsync($"{world.Base}/audit?entityType=PatientHistory&entityId={seen.PatientId}")).JsonAsync();
        Assert.Equal(2, log.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Management_and_managers_never_see_clinical_notes_even_in_the_audit_log()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var seen = await SeenTodayAsync(world, allergies: new[] { new { code = "nsaids", severity = "Mild" } });
        await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), Draft());
        await seen.Doctor.PostJsonAsync(Url(world, seen.AppointmentId, "/sign"));

        var (manager, _, _) = await world.SignedInStaffAsync("Manager");
        foreach (var client in new[] { world.Management, manager })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Url(world, seen.AppointmentId))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{world.Base}/me/doctor/patients/{seen.PatientId}/history")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"{world.Base}/me/visits")).StatusCode);
        }

        var log = await world.Management.GetAsync($"{world.Base}/audit?pageSize=100");
        var text = await log.Content.ReadAsStringAsync();
        Assert.Contains("\"Visit\"", text, StringComparison.Ordinal); // the change is logged...
        Assert.DoesNotContain("Crackles", text, StringComparison.Ordinal); // ...but not what was written
        Assert.DoesNotContain("pneumonia", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Azithromycin", text, StringComparison.Ordinal);
        Assert.DoesNotContain("nsaids", text, StringComparison.Ordinal); // allergies are health details too
    }

    [Fact]
    public async Task Doctors_see_what_they_still_have_to_sign()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var seen = await SeenTodayAsync(world);
        await seen.Doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{seen.AppointmentId}/complete");
        var unsigned = await (await seen.Doctor.GetAsync($"{world.Base}/me/doctor/unsigned")).JsonAsync();
        var item = Assert.Single(unsigned.EnumerateArray());
        Assert.False(item.GetProperty("hasDraft").GetBoolean());

        // Writing after finishing the consultation is allowed: notes are often finished later.
        await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), Draft());
        Assert.True((await (await seen.Doctor.GetAsync($"{world.Base}/me/doctor/unsigned")).JsonAsync())[0].GetProperty("hasDraft").GetBoolean());
        await seen.Doctor.PostJsonAsync(Url(world, seen.AppointmentId, "/sign"));
        Assert.Empty((await (await seen.Doctor.GetAsync($"{world.Base}/me/doctor/unsigned")).JsonAsync()).EnumerateArray());
    }

    [Fact]
    public async Task The_desk_sees_follow_ups_due_and_whether_they_are_booked_but_not_why()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var seen = await SeenTodayAsync(world);
        var due = HospitalWorld.Today.AddDays(7);
        await seen.Doctor.PutJsonAsync(Url(world, seen.AppointmentId), Draft(followUp: due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        await seen.Doctor.PostJsonAsync(Url(world, seen.AppointmentId, "/sign"));

        var response = await world.Management.GetAsync($"{world.Base}/desk/follow-ups");
        Assert.DoesNotContain("Recheck chest", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var item = Assert.Single((await response.JsonAsync()).EnumerateArray());
        Assert.Equal(due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), item.GetProperty("dueDate").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("bookedAppointmentId").ValueKind);

        // The patient sees why, and books it.
        var summary = (await (await seen.Patient.GetAsync($"{world.Base}/me/visits")).JsonAsync())[0];
        Assert.Equal("Recheck chest", summary.GetProperty("followUpNote").GetString());
        var slot = (await world.SlotsAsync(seen.Patient, seen.DoctorId, 7))[2];
        Assert.Equal(HttpStatusCode.Created, (await world.BookAsync(seen.Patient, seen.PatientId, seen.DoctorId, slot)).StatusCode);

        var after = (await (await world.Management.GetAsync($"{world.Base}/desk/follow-ups")).JsonAsync())[0];
        Assert.Equal(due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), after.GetProperty("bookedFor").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await seen.Doctor.GetAsync($"{world.Base}/desk/follow-ups")).StatusCode);
    }

    [Fact]
    public async Task Patients_see_their_familys_visits_but_not_other_peoples()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, doctorId, _) = await world.BookableSignedInDoctorAsync();
        var (parent, _, _) = await world.RegisterPatientAsync("Parent Account");
        var child = await (await parent.PostJsonAsync($"{world.Base}/me/patients", new { fullName = "Little One", dateOfBirth = "2020-02-02", sex = "Male" })).JsonAsync();
        var childId = child.GetProperty("id").GetGuid();
        var slots = await world.SlotsAsync(world.Management, doctorId, 0, desk: true);
        Assert.SkipWhen(slots.Count == 0, "Too close to midnight in Karachi.");
        var appointment = (await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId = childId, doctorId, startsAt = slots[0] })).JsonAsync()).GetProperty("id").GetGuid();
        await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{appointment}/check-in");
        await doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{appointment}/start");
        await doctor.PutJsonAsync(Url(world, appointment), Draft());
        await doctor.PostJsonAsync(Url(world, appointment, "/sign"));

        var visits = await (await parent.GetAsync($"{world.Base}/me/visits")).JsonAsync();
        var visit = Assert.Single(visits.EnumerateArray());
        Assert.Equal("Little One", visit.GetProperty("patientName").GetString());

        var (stranger, _, _) = await world.RegisterPatientAsync("Someone Else");
        Assert.Empty((await (await stranger.GetAsync($"{world.Base}/me/visits")).JsonAsync()).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{world.Base}/me/visits/{visit.GetProperty("id").GetGuid()}")).StatusCode);
    }
}
