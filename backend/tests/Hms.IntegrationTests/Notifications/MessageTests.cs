using System.Net;
using Hms.Application.Abstractions;
using Hms.Domain.Hospitals;
using Hms.Infrastructure.Notifications;
using Hms.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hms.IntegrationTests.Notifications;

[Collection(ApiTestGroup.Name)]
public sealed class MessageTests(ApiFixture api)
{
    private Task<int> DispatchAsync(DateTimeOffset? asOf = null) =>
        api.Factory.Services.GetRequiredService<INotificationDispatcher>().DispatchDueAsync(asOf);

    /// <summary>Dispatches until nothing more is due at that time (other tests' messages may be waiting too).</summary>
    private async Task DispatchAllAsync(DateTimeOffset? asOf = null)
    {
        while (await DispatchAsync(asOf) > 0)
        {
        }
    }

    private static async Task<(HttpClient Patient, Guid PatientId, string Phone, Guid DoctorId, DateTimeOffset Slot)> BookedInThreeDaysAsync(HospitalWorld world)
    {
        var (doctorId, _) = await world.BookableDoctorAsync("Dr Reminder");
        var (patient, phone, _) = await world.RegisterPatientAsync("Hina Reminder");
        var patientId = await world.MyPatientIdAsync(patient);
        var slot = (await world.SlotsAsync(patient, doctorId, 3))[4];
        Assert.Equal(HttpStatusCode.Created, (await world.BookAsync(patient, patientId, doctorId, slot, "Private reason")).StatusCode);
        return (patient, patientId, HospitalWorld.E164(phone), doctorId, slot);
    }

    [Fact]
    public async Task A_booking_sends_a_confirmation_now_and_reminders_a_day_and_two_hours_before()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, _, phone, _, slot) = await BookedInThreeDaysAsync(world);

        await DispatchAllAsync();
        var confirmation = Assert.Single(api.Factory.Messages.To(phone));
        Assert.Equal(Hms.Domain.Notifications.MessageChannel.Sms, confirmation.Channel); // no email on file: a text
        Assert.StartsWith("Appointment booked: Dr Reminder", confirmation.Subject, StringComparison.Ordinal);
        Assert.Contains("Hina Reminder", confirmation.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("Private reason", confirmation.Body, StringComparison.Ordinal); // never the reason for the visit

        await DispatchAllAsync(slot.AddHours(-24).AddMinutes(1));
        Assert.Equal(2, api.Factory.Messages.To(phone).Count);
        Assert.StartsWith("Reminder:", api.Factory.Messages.To(phone)[1].Subject, StringComparison.Ordinal);
        await DispatchAllAsync(slot.AddHours(-2).AddMinutes(1));
        Assert.Equal(3, api.Factory.Messages.To(phone).Count);
    }

    [Fact]
    public async Task Cancelling_stops_the_reminders_and_says_so()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (patient, _, phone, _, slot) = await BookedInThreeDaysAsync(world);
        var id = (await (await patient.GetAsync($"{world.Base}/me/appointments")).JsonAsync())[0].GetProperty("id").GetGuid();
        await patient.PostJsonAsync($"{world.Base}/me/appointments/{id}/cancel", new { reason = "Feeling better" });

        await DispatchAllAsync(slot.AddHours(-1));
        var sent = api.Factory.Messages.To(phone).Select(m => m.Subject).ToList();
        Assert.Equal(2, sent.Count);
        Assert.StartsWith("Appointment cancelled", sent[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Moving_replaces_the_reminders_with_ones_for_the_new_time()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (patient, _, phone, doctorId, slot) = await BookedInThreeDaysAsync(world);
        var id = (await (await patient.GetAsync($"{world.Base}/me/appointments")).JsonAsync())[0].GetProperty("id").GetGuid();
        var later = (await world.SlotsAsync(patient, doctorId, 5))[4];
        Assert.Equal(HttpStatusCode.OK, (await patient.PostJsonAsync($"{world.Base}/me/appointments/{id}/reschedule", new { startsAt = later })).StatusCode);

        // At the old reminder times nothing goes out; at the new ones, it does.
        await DispatchAllAsync(slot.AddHours(-1));
        Assert.Equal(["Appointment booked", "Appointment moved"], api.Factory.Messages.To(phone).Select(m => m.Subject.Split(':')[0]));
        await DispatchAllAsync(later.AddHours(-1));
        Assert.Equal(4, api.Factory.Messages.To(phone).Count);
    }

    [Fact]
    public async Task No_reminders_when_the_patient_or_the_hospital_turned_them_off_but_confirmations_still_go()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var settings = await (await world.Management.GetAsync($"{world.Base}/admin/settings")).JsonAsync();
        Assert.True(settings.GetProperty("sendReminders").GetBoolean());
        var off = await world.Management.PutJsonAsync($"{world.Base}/admin/settings", new
        {
            openingHours = Array.Empty<object>(),
            cancellationCutoffMinutes = 120,
            bookingWindowDays = 30,
            minimumNoticeMinutes = 60,
            sendReminders = false,
        });
        Assert.False((await off.JsonAsync()).GetProperty("sendReminders").GetBoolean());

        var (_, _, phone, _, slot) = await BookedInThreeDaysAsync(world);
        await DispatchAllAsync(slot.AddHours(-1));
        Assert.Single(api.Factory.Messages.To(phone));
    }

    [Fact]
    public async Task A_booking_close_to_its_time_gets_no_late_reminders()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var today = await world.SlotsAsync(world.Management, doctorId, 0, desk: true);
        Assert.SkipWhen(today.Count == 0, "Too close to midnight in Karachi.");

        // Within the hour: only the confirmation, no reminder "two hours before".
        var soon = await world.DeskPatientAsync("Desk Soon");
        await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId = soon, doctorId, startsAt = today[0] });
        Assert.Equal(["BookingConfirmed"], await QueuedForPatientAsync(world, soon));

        // Tomorrow evening: both reminders.
        var later = await world.DeskPatientAsync("Desk Later");
        var tomorrow = (await world.SlotsAsync(world.Management, doctorId, 1, desk: true))[^1];
        await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId = later, doctorId, startsAt = tomorrow });
        Assert.Equal(["BookingConfirmed", "Reminder24Hours", "Reminder2Hours"], await QueuedForPatientAsync(world, later));
    }

    private static async Task<List<string>> QueuedForPatientAsync(HospitalWorld world, Guid patientId)
    {
        var page = await (await world.Management.GetAsync($"{world.Base}/admin/messages?patientId={patientId}")).JsonAsync();
        return [.. page.GetProperty("items").EnumerateArray().Where(n => n.GetProperty("status").GetString() == "Pending")
            .Select(n => n.GetProperty("kind").GetString()!).Order()];
    }

    [Fact]
    public async Task Arriving_cancels_the_reminders_still_waiting()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var patientId = await world.DeskPatientAsync("Early Bird");
        var today = await world.SlotsAsync(world.Management, doctorId, 0, desk: true);
        Assert.SkipWhen(today.Count < 20, "Not enough of today left in Karachi for a slot more than two hours away.");
        var later = today.First(s => s > DateTimeOffset.UtcNow.AddHours(3));
        var booked = await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId, doctorId, startsAt = later })).JsonAsync();
        Assert.Equal(["BookingConfirmed", "Reminder2Hours"], await QueuedForPatientAsync(world, patientId));

        await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{booked.GetProperty("id").GetGuid()}/check-in");
        Assert.Equal(["BookingConfirmed"], await QueuedForPatientAsync(world, patientId));
    }

    [Fact]
    public async Task Email_is_used_when_the_patient_has_an_address()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctorId, _) = await world.BookableDoctorAsync();
        var (patient, phone, _) = await world.RegisterPatientAsync("Email Patient");
        var id = await world.MyPatientIdAsync(patient);
        var email = $"patient-{Guid.NewGuid():N}@example.com";
        await patient.PutJsonAsync($"{world.Base}/me/patients/{id}", new { fullName = "Email Patient", phone, email, dateOfBirth = "1990-05-17", sex = "Male" });
        var slot = (await world.SlotsAsync(patient, doctorId, 2))[0];
        await world.BookAsync(patient, id, doctorId, slot);

        await DispatchAllAsync();
        var mail = Assert.Single(api.Factory.Messages.To(email));
        Assert.Equal(Hms.Domain.Notifications.MessageChannel.Email, mail.Channel);
        Assert.StartsWith("Appointment booked", mail.Subject, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(mail.HospitalName)); // shown as the sender's name
        Assert.Empty(api.Factory.Messages.To(HospitalWorld.E164(phone))); // and no text as well
    }

    [Fact]
    public async Task Failed_sends_are_retried_with_growing_waits_then_given_up_and_management_can_send_again()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, patientId, phone, _, _) = await BookedInThreeDaysAsync(world);
        api.Factory.Messages.Failing[phone] = true;
        try
        {
            var now = DateTimeOffset.UtcNow;
            await DispatchAllAsync(now);
            for (var i = 0; i < 6; i++)
            {
                now = now.AddMinutes(20);
                await DispatchAllAsync(now);
            }
        }
        finally
        {
            api.Factory.Messages.Failing.TryRemove(phone, out _);
        }

        var failed = await (await world.Management.GetAsync($"{world.Base}/admin/messages?status=Failed&patientId={patientId}")).JsonAsync();
        var item = Assert.Single(failed.GetProperty("items").EnumerateArray());
        Assert.Equal(5, item.GetProperty("attempts").GetInt32());
        Assert.Contains("refused", item.GetProperty("lastError").GetString(), StringComparison.Ordinal);

        var retried = await (await world.Management.PostJsonAsync($"{world.Base}/admin/messages/{item.GetProperty("id").GetGuid()}/retry")).JsonAsync();
        Assert.Equal("Pending", retried.GetProperty("status").GetString());
        await DispatchAllAsync();
        Assert.Single(api.Factory.Messages.To(phone));

        var (manager, _, _) = await world.SignedInStaffAsync("Manager");
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync($"{world.Base}/admin/messages")).StatusCode);
    }

    [Fact]
    public async Task Reset_codes_go_by_text_and_are_wiped_from_the_outbox_once_sent()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, localPhone, _) = await world.RegisterPatientAsync("Forgetful Patient");
        var phone = HospitalWorld.E164(localPhone);
        var hospital = new HospitalSnapshot(world.Id, world.Slug, "Test", HospitalStatus.Active, "Asia/Karachi");
        await api.InScopeAsync(t => t.UseHospital(hospital), async (db, services) =>
        {
            var user = await db.Users.SingleAsync(u => u.PhoneNumber == phone && u.HospitalId == world.Id);
            var real = services.GetServices<IPasswordResetNotifier>().First(n => n is not CapturedResetCodes);
            await real.SendAsync(user, "482913", TimeSpan.FromMinutes(15));
        });

        var pending = await (await world.Management.GetAsync($"{world.Base}/admin/messages?status=Pending")).JsonAsync();
        var row = pending.GetProperty("items").EnumerateArray().Single(n => n.GetProperty("kind").GetString() == "PasswordResetCode");
        Assert.DoesNotContain("482913", row.GetRawText(), StringComparison.Ordinal);

        await DispatchAllAsync();
        var text = Assert.Single(api.Factory.Messages.To(phone));
        Assert.Contains("482913", text.Body, StringComparison.Ordinal);

        var sent = await (await world.Management.GetAsync($"{world.Base}/admin/messages?status=Sent")).JsonAsync();
        var after = sent.GetProperty("items").EnumerateArray().Single(n => n.GetProperty("kind").GetString() == "PasswordResetCode");
        Assert.DoesNotContain("482913", after.GetRawText(), StringComparison.Ordinal);
        Assert.Equal("not_failed", await (await world.Management.PostJsonAsync($"{world.Base}/admin/messages/{after.GetProperty("id").GetGuid()}/retry")).ProblemCodeAsync());
    }

    [Fact]
    public async Task A_signed_visit_tells_the_patient_and_the_follow_up_reminder_is_skipped_once_booked()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, doctorId, _) = await world.BookableSignedInDoctorAsync("Dr Follow");
        var (patient, localPhone, _) = await world.RegisterPatientAsync("Follow Patient");
        var phone = HospitalWorld.E164(localPhone);
        var patientId = await world.MyPatientIdAsync(patient);
        var today = await world.SlotsAsync(world.Management, doctorId, 0, desk: true);
        Assert.SkipWhen(today.Count == 0, "Too close to midnight in Karachi.");
        var id = (await (await world.Management.PostJsonAsync($"{world.Base}/desk/appointments", new { patientId, doctorId, startsAt = today[0] })).JsonAsync()).GetProperty("id").GetGuid();
        await world.Management.PostJsonAsync($"{world.Base}/desk/appointments/{id}/check-in");
        await doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{id}/start");
        var due = HospitalWorld.Today.AddDays(10);
        await doctor.PutJsonAsync($"{world.Base}/me/doctor/appointments/{id}/visit", new
        {
            chiefComplaint = "Headache",
            followUpDate = due.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            followUpNote = "Check blood pressure",
        });
        await doctor.PostJsonAsync($"{world.Base}/me/doctor/appointments/{id}/visit/sign");

        await DispatchAllAsync();
        var summary = api.Factory.Messages.To(phone)[^1];
        Assert.Equal("Your visit summary from " + summary.HospitalName, summary.Subject);
        Assert.DoesNotContain("Headache", summary.Body, StringComparison.Ordinal);

        // The patient books the follow-up before the reminder is due: the reminder is skipped.
        var slot = (await world.SlotsAsync(patient, doctorId, 9))[0];
        await world.BookAsync(patient, patientId, doctorId, slot);
        var before = api.Factory.Messages.To(phone).Count;
        await DispatchAllAsync(DateTimeOffset.UtcNow.AddDays(8));
        Assert.DoesNotContain(api.Factory.Messages.To(phone).Skip(before), m => m.Subject.StartsWith("Time to book", StringComparison.Ordinal));
        var skipped = await (await world.Management.GetAsync($"{world.Base}/admin/messages?status=Skipped&patientId={patientId}")).JsonAsync();
        Assert.Contains(skipped.GetProperty("items").EnumerateArray(), n => n.GetProperty("kind").GetString() == "FollowUpDue");
    }
}
