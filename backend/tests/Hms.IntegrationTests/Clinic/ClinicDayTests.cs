using System.Globalization;
using System.Net;
using System.Text.Json;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Clinic;

[Collection(ApiTestGroup.Name)]
public sealed class ClinicDayTests(ApiFixture api)
{
    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Books the desk's free slots today for new desk patients. Skips the test close to midnight in Karachi.</summary>
    private static async Task<List<(Guid Appointment, Guid Patient)>> BookTodayAsync(HospitalWorld world, Guid doctorId, int count)
    {
        var slots = await world.SlotsAsync(world.Management, doctorId, 0, desk: true);
        Assert.SkipWhen(slots.Count < count, "Too close to midnight in the hospital's time zone for today's slots.");
        var booked = new List<(Guid, Guid)>();
        for (var i = 0; i < count; i++)
        {
            var patientId = await world.DeskPatientAsync($"Queue Patient {i + 1}");
            var response = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId, doctorId, startsAt = slots[i] });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            booked.Add(((await response.JsonAsync()).GetProperty("id").GetGuid(), patientId));
        }

        return booked;
    }

    private static Task<HttpResponseMessage> CheckInAsync(HospitalWorld world, Guid id, object? body = null) =>
        world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{id}/check-in", body);

    private static int Token(JsonElement a) => a.GetProperty("tokenNumber").GetInt32();

    [Fact]
    public async Task Tokens_follow_arrival_order_and_the_doctor_calls_patients_in_that_order()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, doctorId, _) = await world.BookableSignedInDoctorAsync();
        var booked = await BookTodayAsync(world, doctorId, 3);

        // The second patient arrives first: arrival, not booking time, decides the order.
        var first = await (await CheckInAsync(world, booked[1].Appointment)).JsonAsync();
        var second = await (await CheckInAsync(world, booked[0].Appointment)).JsonAsync();
        var third = await (await CheckInAsync(world, booked[2].Appointment)).JsonAsync();
        Assert.Equal([1, 2, 3], new[] { Token(first), Token(second), Token(third) });
        Assert.Equal("CheckedIn", first.GetProperty("status").GetString());
        Assert.Equal(0, first.GetProperty("peopleAhead").GetInt32());
        Assert.Equal(2, third.GetProperty("peopleAhead").GetInt32());

        var day = await (await doctor.GetAsync($"{world.Base}/me/doctor/day")).JsonAsync();
        Assert.Equal([1, 2, 3], day.GetProperty("waiting").EnumerateArray().Select(Token));
        Assert.Equal(JsonValueKind.Null, day.GetProperty("nowSeeing").ValueKind);

        var called = await (await doctor.PostJsonAsync($"{world.Base}/me/doctor/queue/next")).JsonAsync();
        Assert.Equal((1, "InConsultation"), (Token(called), called.GetProperty("status").GetString()));
        var again = await doctor.PostJsonAsync($"{world.Base}/me/doctor/queue/next");
        Assert.Equal("finish_current_first", await again.ProblemCodeAsync());

        Assert.Equal(HttpStatusCode.OK, (await doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{called.GetProperty("id").GetGuid()}/complete")).StatusCode);

        // An emergency: the doctor calls token 3 out of turn, then token 2 is next.
        var outOfTurn = await (await doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{third.GetProperty("id").GetGuid()}/start")).JsonAsync();
        Assert.Equal(3, Token(outOfTurn));
        await doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{third.GetProperty("id").GetGuid()}/complete");
        var next = await (await doctor.PostJsonAsync($"{world.Base}/me/doctor/queue/next")).JsonAsync();
        Assert.Equal(2, Token(next));
        await doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{next.GetProperty("id").GetGuid()}/complete");

        Assert.Equal("queue_empty", await (await doctor.PostJsonAsync($"{world.Base}/me/doctor/queue/next")).ProblemCodeAsync());
        day = await (await doctor.GetAsync($"{world.Base}/me/doctor/day")).JsonAsync();
        Assert.Equal(3, day.GetProperty("finished").GetArrayLength());
        Assert.Empty(day.GetProperty("waiting").EnumerateArray());

        // Completed is final.
        Assert.Equal("invalid_status_change", await (await doctor.PostJsonAsync(
            $"{world.Base}/me/doctor/appointments/{next.GetProperty("id").GetGuid()}/complete")).ProblemCodeAsync());
    }

    [Fact]
    public async Task Check_in_is_for_today_once_and_a_mistake_can_be_undone()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var booked = await BookTodayAsync(world, doctorId, 2);

        var tomorrowSlot = (await world.SlotsAsync(world.Management, doctorId, 1, desk: true))[0];
        var tomorrow = await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments",
            new { patientId = booked[0].Patient, doctorId, startsAt = tomorrowSlot })).JsonAsync();
        Assert.Equal("not_today", await (await CheckInAsync(world, tomorrow.GetProperty("id").GetGuid())).ProblemCodeAsync());

        var checkedIn = await (await CheckInAsync(world, booked[0].Appointment)).JsonAsync();
        Assert.Equal(1, Token(checkedIn));
        Assert.Equal("invalid_status_change", await (await CheckInAsync(world, booked[0].Appointment)).ProblemCodeAsync());

        var undone = await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{booked[0].Appointment}/undo-check-in")).JsonAsync();
        Assert.Equal("Booked", undone.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, undone.GetProperty("tokenNumber").ValueKind);

        // Tokens are never reused, so a number already called out cannot belong to two people.
        Assert.Equal(2, Token(await (await CheckInAsync(world, booked[1].Appointment)).JsonAsync()));
        Assert.Equal(3, Token(await (await CheckInAsync(world, booked[0].Appointment)).JsonAsync()));

        // Cancelled (left before being seen) leaves the queue.
        var left = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{booked[1].Appointment}/cancel", new { reason = "Left before being seen" });
        Assert.Equal("Cancelled", (await left.JsonAsync()).GetProperty("status").GetString());
        var queues = await (await world.Management.GetAsync($"{world.Base}/desk/queues")).JsonAsync();
        Assert.Equal([3], queues[0].GetProperty("waiting").EnumerateArray().Select(Token));
    }

    [Fact]
    public async Task Fees_are_taken_once_with_a_receipt_or_waived_with_a_reason()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync(fee: 2000);
        var booked = await BookTodayAsync(world, doctorId, 3);

        var paidAtCheckIn = await (await CheckInAsync(world, booked[0].Appointment, new { payWith = "Cash" })).JsonAsync();
        Assert.Equal(("Paid", "Cash"), (paidAtCheckIn.GetProperty("feeStatus").GetString(), paidAtCheckIn.GetProperty("paymentMethod").GetString()));
        Assert.Equal("RCT-000001", paidAtCheckIn.GetProperty("receiptNumber").GetString());

        var paid = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{booked[1].Appointment}/payment", new { method = "Card" });
        Assert.Equal("RCT-000002", (await paid.JsonAsync()).GetProperty("receiptNumber").GetString());
        var twice = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{booked[1].Appointment}/payment", new { method = "Cash" });
        Assert.Equal("fee_already_settled", await twice.ProblemCodeAsync());

        // A refused payment does not use up a receipt number.
        var next = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{booked[2].Appointment}/payment", new { method = "MobileWallet" });
        Assert.Equal("RCT-000003", (await next.JsonAsync()).GetProperty("receiptNumber").GetString());

        var other = await BookTodayAsync(world, doctorId, 1);
        var noNote = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{other[0].Appointment}/waive-fee", new { note = " " });
        Assert.Equal(HttpStatusCode.BadRequest, noNote.StatusCode);
        var waived = await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{other[0].Appointment}/waive-fee",
            new { note = "Hospital staff" })).JsonAsync();
        Assert.Equal(("Waived", "Hospital staff"), (waived.GetProperty("feeStatus").GetString(), waived.GetProperty("feeNote").GetString()));

        var unknownMethod = await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{other[0].Appointment}/payment", new { method = "Cheque" });
        Assert.Equal(HttpStatusCode.BadRequest, unknownMethod.StatusCode);
    }

    [Fact]
    public async Task Walk_ins_join_the_queue_without_taking_a_slot()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, doctorId, _) = await world.BookableSignedInDoctorAsync();
        var booked = await BookTodayAsync(world, doctorId, 1);
        await CheckInAsync(world, booked[0].Appointment);
        var slotsBefore = await world.SlotsAsync(world.Management, doctorId, 0, desk: true);

        var walkInPatient = await world.DeskPatientAsync("Rashid Walk In");
        var added = await world.Management.PostJsonAsync($"{world.Base}/desk/walk-ins",
            new { patientId = walkInPatient, doctorId, reason = "Fever", payWith = "Cash" });
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        var walkIn = await added.JsonAsync();
        Assert.Equal(("WalkIn", "CheckedIn", 2), (walkIn.GetProperty("source").GetString(), walkIn.GetProperty("status").GetString(), Token(walkIn)));
        Assert.Equal("Paid", walkIn.GetProperty("feeStatus").GetString());
        Assert.Equal(1, walkIn.GetProperty("peopleAhead").GetInt32());

        // The walk-in takes no slot from booked patients.
        Assert.Equal(slotsBefore.Count, (await world.SlotsAsync(world.Management, doctorId, 0, desk: true)).Count);

        // One per doctor per day: a patient who already has an appointment today is checked in instead.
        Assert.Equal("already_booked_that_day", await (await world.Management.PostJsonAsync($"{world.Base}/desk/walk-ins",
            new { patientId = booked[0].Patient, doctorId })).ProblemCodeAsync());

        var day = await (await doctor.GetAsync($"{world.Base}/me/doctor/day")).JsonAsync();
        Assert.Equal([1, 2], day.GetProperty("waiting").EnumerateArray().Select(Token));
        // A walk-in has no booking to go back to.
        Assert.Equal("walk_in_undo", await (await world.Management.PostJsonAsync(
            $"{world.Base}/desk/appointments/{walkIn.GetProperty("id").GetGuid()}/undo-check-in")).ProblemCodeAsync());
    }

    [Fact]
    public async Task Walk_ins_only_when_the_doctor_is_in_today()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var patientId = await world.DeskPatientAsync();

        // A doctor whose only clinic is on another weekday.
        var dept = await world.CreateDepartmentAsync("Dermatology");
        var (otherDay, _, _, _) = await world.CreateDoctorAsync(dept, "Dr Not Today");
        var notToday = HospitalWorld.Today.AddDays(1).DayOfWeek.ToString();
        await world.Management.PutJsonAsync($"{world.Base}/admin/doctors/{otherDay}/schedule",
            new { sessions = new[] { new { day = notToday, start = "09:00", end = "12:00" } } });
        Assert.Equal("doctor_not_working_today", await (await world.Management.PostJsonAsync($"{world.Base}/desk/walk-ins",
            new { patientId, doctorId = otherDay })).ProblemCodeAsync());

        var (away, _) = await world.BookableDoctorAsync("Dr Away");
        var timeOff = await world.Management.PostJsonAsync($"{world.Base}/admin/doctors/{away}/time-off",
            new { startDate = Iso(HospitalWorld.Today), endDate = Iso(HospitalWorld.Today), reason = "Sick" });
        Assert.Equal(HttpStatusCode.Created, timeOff.StatusCode);
        Assert.Equal("doctor_away", await (await world.Management.PostJsonAsync($"{world.Base}/desk/walk-ins",
            new { patientId, doctorId = away })).ProblemCodeAsync());

        var (open, _) = await world.BookableDoctorAsync("Dr Open");
        var holiday = await world.Management.PostJsonAsync($"{world.Base}/admin/holidays", new { date = Iso(HospitalWorld.Today), name = "Kashmir Day" });
        Assert.Equal(HttpStatusCode.Created, holiday.StatusCode);
        Assert.Equal("hospital_closed", await (await world.Management.PostJsonAsync($"{world.Base}/desk/walk-ins",
            new { patientId, doctorId = open })).ProblemCodeAsync());
    }

    [Fact]
    public async Task No_shows_only_after_the_time_has_ended_and_the_sweep_leaves_arrived_patients_alone()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var booked = await BookTodayAsync(world, doctorId, 3);

        Assert.Equal("too_early_for_no_show", await (await world.Management.PostJsonAsync(
            $"{world.Base}/desk/appointments/{booked[0].Appointment}/no-show")).ProblemCodeAsync());

        // As if the clock had moved on: all three slots ended in the last few minutes, today.
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < 3; i++)
        {
            await world.SetAppointmentTimeAsync(booked[i].Appointment, now.AddMinutes(-18 + (i * 5)), now.AddMinutes(-13 + (i * 5)), HospitalWorld.Today);
        }

        Assert.SkipWhen(DateOnly.FromDateTime(now.AddHours(5).AddMinutes(-18).DateTime) != HospitalWorld.Today, "Too close to midnight in Karachi.");
        var marked = await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{booked[0].Appointment}/no-show")).JsonAsync();
        Assert.Equal("NoShow", marked.GetProperty("status").GetString());

        await CheckInAsync(world, booked[1].Appointment); // late, but here
        var sweep = await (await world.Management.PostJsonAsync($"{world.Base}/desk/no-shows")).JsonAsync();
        Assert.Equal(1, sweep.GetProperty("marked").GetInt32());

        var day = await (await world.Management.GetAsync($"{world.Base}/desk/appointments?date={Iso(HospitalWorld.Today)}")).JsonAsync();
        Assert.Equal(["NoShow", "CheckedIn", "NoShow"], day.EnumerateArray().Select(a => a.GetProperty("status").GetString()));

        // A missed appointment has no fee to take, and its time is free again.
        Assert.Equal("appointment_closed", await (await world.Management.PostJsonAsync(
            $"{world.Base}/desk/appointments/{booked[0].Appointment}/payment", new { method = "Cash" })).ProblemCodeAsync());
    }

    [Fact]
    public async Task The_waiting_room_screen_shows_tokens_and_never_names()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, doctorId, departmentId) = await world.BookableSignedInDoctorAsync("Dr Board");
        var booked = await BookTodayAsync(world, doctorId, 3);
        foreach (var (appointment, _) in booked)
        {
            await CheckInAsync(world, appointment);
        }

        await doctor.PostJsonAsync($"{world.Base}/me/doctor/queue/next");

        using var anonymous = world.NewClient();
        var response = await anonymous.GetAsync($"{world.Base}/queue-board?departmentId={departmentId}");
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Queue Patient", text, StringComparison.Ordinal);
        Assert.DoesNotContain("MRN-", text, StringComparison.Ordinal);
        var board = Assert.Single((await response.JsonAsync()).EnumerateArray());
        Assert.Equal(("Dr Board", 1, 2), (board.GetProperty("doctorName").GetString(), board.GetProperty("nowSeeing").GetInt32(), board.GetProperty("waiting").GetInt32()));
        Assert.Equal([2, 3], board.GetProperty("next").EnumerateArray().Select(t => t.GetInt32()));
    }

    [Fact]
    public async Task Each_side_does_only_its_own_part()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, doctorId, _) = await world.BookableSignedInDoctorAsync("Dr One");
        var (otherDoctor, _, _) = await world.BookableSignedInDoctorAsync("Dr Two");
        var booked = await BookTodayAsync(world, doctorId, 1);
        await CheckInAsync(world, booked[0].Appointment);

        // Another doctor cannot call this patient, and a doctor cannot use the desk.
        Assert.Equal(HttpStatusCode.NotFound, (await otherDoctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{booked[0].Appointment}/start")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await doctor.PostJsonAsync($"{world.Base}/desk/appointments/{booked[0].Appointment}/check-in")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await world.Management.GetAsync($"{world.Base}/me/doctor/day")).StatusCode);
        var (patient, _, _) = await world.RegisterPatientAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await patient.GetAsync($"{world.Base}/desk/queues")).StatusCode);
    }

    [Fact]
    public async Task Busy_desks_never_hand_out_the_same_token_and_one_patient_at_a_time_holds_under_a_race()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, doctorId, _) = await world.BookableSignedInDoctorAsync();
        var booked = await BookTodayAsync(world, doctorId, 6);

        var results = await Task.WhenAll(booked.Select(b => CheckInAsync(world, b.Appointment)));
        var tokens = new List<int>();
        foreach (var r in results)
        {
            tokens.Add(Token(await r.JsonAsync()));
        }

        Assert.Equal([1, 2, 3, 4, 5, 6], tokens.Order());

        var calls = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => doctor.PostJsonAsync($"{world.Base}/me/doctor/queue/next")));
        Assert.Single(calls, c => c.StatusCode == HttpStatusCode.OK);
        Assert.All(calls.Where(c => c.StatusCode != HttpStatusCode.OK), c => Assert.Equal(HttpStatusCode.Conflict, c.StatusCode));
    }

    [Fact]
    public async Task A_patient_sees_their_token_and_how_many_are_ahead()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var others = await BookTodayAsync(world, doctorId, 2);
        foreach (var (appointment, _) in others)
        {
            await CheckInAsync(world, appointment);
        }

        var (patient, _, _) = await world.RegisterPatientAsync();
        var me = await world.MyPatientIdAsync(patient);
        var slots = await world.SlotsAsync(world.Management, doctorId, 0, desk: true);
        Assert.SkipWhen(slots.Count == 0, "Too close to midnight in Karachi.");
        var mine = await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId = me, doctorId, startsAt = slots[0] })).JsonAsync();
        await CheckInAsync(world, mine.GetProperty("id").GetGuid());

        var list = await (await patient.GetAsync($"{world.Base}/me/appointments")).JsonAsync();
        var item = Assert.Single(list.EnumerateArray());
        Assert.Equal((3, 2), (Token(item), item.GetProperty("peopleAhead").GetInt32()));
    }
}
