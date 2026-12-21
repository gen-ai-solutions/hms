using Hms.Application.Abstractions;
using Hms.Application.Booking;
using Hms.Application.Patients;
using Hms.Domain.Appointments;
using Hms.Domain.Audit;
using Hms.Domain.Common;
using Hms.Domain.Visits;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Visits;

/// <summary>A doctor writing visit records and reading the history of patients booked with them.</summary>
public interface IDoctorVisitService
{
    Task<VisitWorkspaceDto> GetAsync(Guid appointmentId, CancellationToken ct = default);

    Task<VisitDto> SaveAsync(Guid appointmentId, SaveVisitRequest request, CancellationToken ct = default);

    Task<VisitDto> SignAsync(Guid appointmentId, CancellationToken ct = default);

    Task<VisitDto> AddAddendumAsync(Guid appointmentId, AddendumRequest request, CancellationToken ct = default);

    Task<PatientHistoryDto> HistoryAsync(Guid patientId, CancellationToken ct = default);

    Task<IReadOnlyList<UnsignedItem>> UnsignedAsync(CancellationToken ct = default);
}

internal sealed class DoctorVisitService(
    IHmsDbContext db,
    ICurrentUser currentUser,
    BookingEngine engine,
    IAuditLog audit,
    Notifications.PatientMessages messages,
    TimeProvider clock) : IDoctorVisitService
{
    /// <summary>A visit can be written once the doctor has called the patient, and afterwards.</summary>
    private static bool IsOpen(Appointment a) => a.Status is AppointmentStatus.InConsultation or AppointmentStatus.Completed;

    public async Task<VisitWorkspaceDto> GetAsync(Guid appointmentId, CancellationToken ct = default)
    {
        var (appointment, _) = await MineAsync(appointmentId, ct);
        var patient = await db.Patients.SingleAsync(p => p.Id == appointment.PatientId, ct);
        var visit = await db.Visits.FirstOrDefaultAsync(v => v.AppointmentId == appointmentId, ct);
        await audit.RecordAsync(AuditAction.View, "Visit", visit?.Id.ToString() ?? appointmentId.ToString(), new { appointmentId }, ct);
        return new VisitWorkspaceDto(
            (await engine.MapAsync([appointment], ct))[0],
            patient.ToProfile(engine.Today),
            visit is null ? null : (await VisitMapping.ToDoctorDtosAsync(db, [visit], ct))[0],
            IsOpen(appointment));
    }

    public async Task<VisitDto> SaveAsync(Guid appointmentId, SaveVisitRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var (appointment, doctorId) = await MineAsync(appointmentId, ct);
        if (!IsOpen(appointment))
        {
            throw new BusinessRuleException("visit_not_open", "Call the patient in before writing the visit.");
        }

        var diagnoses = (request.Diagnoses ?? []).Select((d, i) => Diagnosis.Create(d.Description, d.Code, i)).ToList();
        var prescription = (request.Prescription ?? [])
            .Select((p, i) => PrescriptionLine.Create(p.Medicine, p.Dose, p.Frequency, p.DurationDays, p.Instructions, p.AllergyOverrideReason, i))
            .ToList();
        await CheckAllergiesAsync(appointment.PatientId, prescription, ct);

        var now = clock.GetUtcNow();
        var visit = await db.Visits.FirstOrDefaultAsync(v => v.AppointmentId == appointmentId, ct);
        if (visit is null)
        {
            visit = Visit.Start(appointment.Id, appointment.PatientId, doctorId, now);
            db.Visits.Add(visit);
        }

        visit.Write(request.Vitals, request.ChiefComplaint, request.ClinicalNotes, diagnoses, prescription, request.AdviceToPatient,
            request.FollowUpDate, request.FollowUpNote, appointment.LocalDate, now);
        await db.SaveChangesAsync(ct);
        return (await VisitMapping.ToDoctorDtosAsync(db, [visit], ct))[0];
    }

    public async Task<VisitDto> SignAsync(Guid appointmentId, CancellationToken ct = default)
    {
        await MineAsync(appointmentId, ct);
        var visit = await db.Visits.FirstOrDefaultAsync(v => v.AppointmentId == appointmentId, ct)
            ?? throw new BusinessRuleException("visit_incomplete", "Write the visit before signing it.");
        visit.Sign(currentUser.RequiredUserId, clock.GetUtcNow());
        await messages.VisitSignedAsync(visit, ct);
        await db.SaveChangesAsync(ct);
        return (await VisitMapping.ToDoctorDtosAsync(db, [visit], ct))[0];
    }

    public async Task<VisitDto> AddAddendumAsync(Guid appointmentId, AddendumRequest request, CancellationToken ct = default)
    {
        await MineAsync(appointmentId, ct);
        var visit = await db.Visits.FirstOrDefaultAsync(v => v.AppointmentId == appointmentId, ct) ?? throw new NotFoundException("Visit");
        visit.AddAddendum(currentUser.RequiredUserId, currentUser.FullName ?? "Doctor", request?.Text, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return (await VisitMapping.ToDoctorDtosAsync(db, [visit], ct))[0];
    }

    /// <summary>
    /// The patient's signed visits with every doctor at this hospital, for continuity of care,
    /// plus this doctor's own drafts. Only for a patient who has (or had) an appointment with
    /// this doctor; anyone else is "not found", so a doctor cannot look people up.
    /// </summary>
    public async Task<PatientHistoryDto> HistoryAsync(Guid patientId, CancellationToken ct = default)
    {
        var doctorId = await MyDoctorIdAsync(ct);
        if (!await db.Appointments.AnyAsync(a => a.PatientId == patientId && a.DoctorId == doctorId && a.Status != AppointmentStatus.Cancelled, ct))
        {
            throw new NotFoundException("Patient");
        }

        var patient = await db.Patients.SingleAsync(p => p.Id == patientId, ct);
        var visits = await db.Visits
            .Where(v => v.PatientId == patientId && (v.Status == VisitStatus.Final || v.DoctorId == doctorId))
            .OrderByDescending(v => v.CreatedAt).Take(50).ToListAsync(ct);
        await audit.RecordAsync(AuditAction.View, "PatientHistory", patientId.ToString(), new { visits = visits.Count }, ct);
        return new PatientHistoryDto(patient.ToProfile(engine.Today), await VisitMapping.ToDoctorDtosAsync(db, visits, ct));
    }

    public async Task<IReadOnlyList<UnsignedItem>> UnsignedAsync(CancellationToken ct = default)
    {
        var doctorId = await MyDoctorIdAsync(ct);
        var since = engine.Today.AddDays(-30);
        var rows = await (from a in db.Appointments
                          join p in db.Patients on a.PatientId equals p.Id
                          join v in db.Visits on a.Id equals v.AppointmentId into vs
                          from v in vs.DefaultIfEmpty()
                          where a.DoctorId == doctorId && a.LocalDate >= since
                              && (a.Status == AppointmentStatus.Completed || a.Status == AppointmentStatus.InConsultation)
                              && (v == null || v.Status == VisitStatus.Draft)
                          orderby a.StartsAt
                          select new { a.Id, a.LocalDate, a.StartsAt, p.FullName, HasDraft = v != null }).ToListAsync(ct);
        return [.. rows.Select(r => new UnsignedItem(r.Id, r.LocalDate,
            Hospitals.HospitalClock.ToLocal(r.StartsAt, engine.TimeZoneId).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            r.FullName, r.HasDraft))];
    }

    /// <summary>
    /// A recorded medicine allergy blocks the line unless the doctor gives a reason, which is
    /// kept on the line. The message names the allergy, so the doctor can change the medicine.
    /// </summary>
    private async Task CheckAllergiesAsync(Guid patientId, List<PrescriptionLine> prescription, CancellationToken ct)
    {
        if (prescription.Count == 0) return;
        var patient = await db.Patients.SingleAsync(p => p.Id == patientId, ct);
        var unexplained = MedicineAllergyCheck.Find(prescription, patient.Allergies)
            .Where(m => prescription[m.Line].AllergyOverrideReason is null)
            .GroupBy(m => m.Line)
            .ToDictionary(
                g => $"prescription[{g.Key}].allergyOverrideReason",
                g => new[] { $"{patient.FullName} has a recorded allergy to {string.Join(", ", g.Select(m => m.AllergenName))}. Change the medicine, or give a reason to prescribe it anyway." });
        if (unexplained.Count > 0)
        {
            throw new ValidationException("allergy_warning", "A medicine matches one of the patient's recorded allergies.", unexplained);
        }
    }

    private async Task<(Appointment Appointment, Guid DoctorId)> MineAsync(Guid appointmentId, CancellationToken ct)
    {
        var doctorId = await MyDoctorIdAsync(ct);
        var appointment = await db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctorId, ct)
            ?? throw new NotFoundException("Appointment");
        return (appointment, doctorId);
    }

    private async Task<Guid> MyDoctorIdAsync(CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId;
        return await db.Doctors.Where(d => d.UserId == userId).Select(d => (Guid?)d.Id).FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("no_doctor_profile", "Your doctor profile has not been set up yet. Ask management.");
    }
}
