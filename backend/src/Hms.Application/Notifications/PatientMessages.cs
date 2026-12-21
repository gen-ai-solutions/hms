using Hms.Application.Abstractions;
using Hms.Application.Hospitals;
using Hms.Application.Setup;
using Hms.Domain.Appointments;
using Hms.Domain.Notifications;
using Hms.Domain.Patients;
using Hms.Domain.Visits;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Notifications;

/// <summary>
/// Queues the messages patients get when something happens to their appointment or visit.
/// Called by the services that make the change, before they save, so the messages are
/// written in the same transaction (if the change fails, no message goes out, and the other
/// way round). Sending happens later, in the dispatcher.
/// </summary>
public sealed class PatientMessages(IHmsDbContext db, ITenantContext tenant, TimeProvider clock)
{
    /// <summary>Reminders are sent this long before the appointment.</summary>
    public static readonly TimeSpan[] ReminderLeads = [TimeSpan.FromHours(24), TimeSpan.FromHours(2)];

    public async Task BookedAsync(Appointment appointment, CancellationToken ct)
    {
        var (facts, patient, remind) = await LoadAsync(appointment, ct);
        Queue(NotificationKind.BookingConfirmed, appointment, patient, facts, clock.GetUtcNow());
        if (remind) QueueReminders(appointment, patient, facts);
    }

    public async Task MovedAsync(Appointment appointment, CancellationToken ct)
    {
        await CancelPendingAsync(appointment.Id, ct);
        var (facts, patient, remind) = await LoadAsync(appointment, ct);
        Queue(NotificationKind.AppointmentMoved, appointment, patient, facts, clock.GetUtcNow());
        if (remind) QueueReminders(appointment, patient, facts);
    }

    public async Task CancelledAsync(Appointment appointment, CancellationToken ct)
    {
        await CancelPendingAsync(appointment.Id, ct);
        var (facts, patient, _) = await LoadAsync(appointment, ct);
        Queue(NotificationKind.AppointmentCancelled, appointment, patient, facts, clock.GetUtcNow());
    }

    /// <summary>The patient arrived or the appointment is over (checked in, no-show): reminders still waiting are no longer needed.</summary>
    public Task AppointmentClosedAsync(Guid appointmentId, CancellationToken ct) => CancelPendingAsync(appointmentId, ct);

    /// <summary>A signed visit: tell the patient the summary is ready, and remind them to book a follow-up three days before it is due.</summary>
    public async Task VisitSignedAsync(Visit visit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(visit);
        var patient = await db.Patients.SingleAsync(p => p.Id == visit.PatientId, ct);
        var hospital = await db.Hospitals.Where(h => h.Id == tenant.RequiredHospitalId).Select(h => h.Name).SingleAsync(ct);
        var doctor = await (from d in db.Doctors join u in db.Users on d.UserId equals u.Id where d.Id == visit.DoctorId select u.FullName).SingleAsync(ct);
        var (channel, recipient) = Address(patient);
        var now = clock.GetUtcNow();
        var (subject, body) = MessageTemplates.VisitSummaryReady(hospital, patient.FullName, doctor);
        db.Notifications.Add(Notification.Create(NotificationKind.VisitSummaryReady, channel, recipient, subject, body, now, now,
            patient.Id, visit.AppointmentId, visit.Id));

        if (visit.FollowUpDate is { } due && patient.ReceiveReminders)
        {
            var zone = tenant.Hospital!.TimeZoneId;
            var at = HospitalClock.ToUtc(due.AddDays(-3), new TimeOnly(9, 0), zone);
            (subject, body) = MessageTemplates.FollowUpDue(hospital, patient.FullName, doctor, due);
            db.Notifications.Add(Notification.Create(NotificationKind.FollowUpDue, channel, recipient, subject, body, at, now,
                patient.Id, visit.AppointmentId, visit.Id));
        }
    }

    /// <summary>Email when the patient has an address, otherwise a text to their phone.</summary>
    public static (MessageChannel Channel, string Recipient) Address(Patient patient)
    {
        ArgumentNullException.ThrowIfNull(patient);
        return patient.Email is { Length: > 0 } email ? (MessageChannel.Email, email) : (MessageChannel.Sms, patient.Phone);
    }

    private void Queue(NotificationKind kind, Appointment a, Patient patient, AppointmentFacts facts, DateTimeOffset sendAfter)
    {
        var (channel, recipient) = Address(patient);
        var (subject, body) = MessageTemplates.Appointment(kind, facts);
        db.Notifications.Add(Notification.Create(kind, channel, recipient, subject, body, sendAfter, clock.GetUtcNow(), patient.Id, a.Id));
    }

    private void QueueReminders(Appointment a, Patient patient, AppointmentFacts facts)
    {
        var now = clock.GetUtcNow();
        foreach (var (lead, kind) in ReminderLeads.Zip([NotificationKind.Reminder24Hours, NotificationKind.Reminder2Hours]))
        {
            // A reminder whose time has already passed (a booking made the same afternoon) is not sent late.
            var at = a.StartsAt - lead;
            if (at > now) Queue(kind, a, patient, facts, at);
        }
    }

    private async Task CancelPendingAsync(Guid appointmentId, CancellationToken ct)
    {
        var pending = await db.Notifications
            .Where(n => n.AppointmentId == appointmentId && n.Status == NotificationStatus.Pending
                && (n.Kind == NotificationKind.Reminder24Hours || n.Kind == NotificationKind.Reminder2Hours))
            .ToListAsync(ct);
        foreach (var n in pending) n.Cancel();
    }

    private async Task<(AppointmentFacts Facts, Patient Patient, bool Remind)> LoadAsync(Appointment a, CancellationToken ct)
    {
        var patient = await db.Patients.SingleAsync(p => p.Id == a.PatientId, ct);
        var hospital = await db.Hospitals.Where(h => h.Id == tenant.RequiredHospitalId)
            .Select(h => new { h.Name, h.ContactPhone, h.Slug, h.TimeZoneId }).SingleAsync(ct);
        var doctor = await (from d in db.Doctors
                            join u in db.Users on d.UserId equals u.Id
                            join dep in db.Departments on d.DepartmentId equals dep.Id
                            where d.Id == a.DoctorId
                            select new { u.FullName, Department = dep.Name }).SingleAsync(ct);
        var settings = await HospitalSetupService.LoadSettingsAsync(db, tenant, ct);
        var facts = new AppointmentFacts(hospital.Name, hospital.ContactPhone, patient.FullName, doctor.FullName, doctor.Department,
            HospitalClock.ToLocal(a.StartsAt, hospital.TimeZoneId), hospital.Slug);
        return (facts, patient, settings.SendReminders && patient.ReceiveReminders);
    }
}
