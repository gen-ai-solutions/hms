using Hms.Application.Abstractions;
using Hms.Domain.Visits;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Visits;

internal static class VisitMapping
{
    /// <summary>Visits with their date and doctor names, for doctors.</summary>
    public static async Task<IReadOnlyList<VisitDto>> ToDoctorDtosAsync(IHmsDbContext db, IReadOnlyList<Visit> visits, CancellationToken ct)
    {
        var context = await ContextAsync(db, visits, ct);
        return [.. visits.Select(v =>
        {
            var c = context[v.Id];
            return new VisitDto(v.Id, v.AppointmentId, c.Date, c.Doctor, c.Department, v.Status, v.Vitals, v.Vitals?.BodyMassIndex,
                v.ChiefComplaint, v.ClinicalNotes, v.Diagnoses, v.Prescription, v.AdviceToPatient, v.FollowUpDate, v.FollowUpNote,
                v.Addenda, v.UpdatedAt, v.SignedAt);
        })];
    }

    /// <summary>Visits for the patient: clinical notes left out; addenda as plain text with their date.</summary>
    public static async Task<IReadOnlyList<PatientVisitDto>> ToPatientDtosAsync(IHmsDbContext db, IReadOnlyList<Visit> visits, CancellationToken ct)
    {
        var context = await ContextAsync(db, visits, ct);
        return [.. visits.Select(v =>
        {
            var c = context[v.Id];
            return new PatientVisitDto(v.Id, c.Date, c.Patient, c.Doctor, c.Department, v.Vitals, v.ChiefComplaint, v.Diagnoses,
                v.Prescription, v.AdviceToPatient, v.FollowUpDate, v.FollowUpNote,
                [.. v.Addenda.Select(a => $"{a.At:yyyy-MM-dd}: {a.Text}")], v.SignedAt);
        })];
    }

    private sealed record Context(DateOnly Date, string Patient, string Doctor, string Department);

    private static async Task<Dictionary<Guid, Context>> ContextAsync(IHmsDbContext db, IReadOnlyList<Visit> visits, CancellationToken ct)
    {
        var ids = visits.Select(v => v.AppointmentId).ToList();
        var rows = await (from a in db.Appointments
                          join p in db.Patients on a.PatientId equals p.Id
                          join d in db.Doctors on a.DoctorId equals d.Id
                          join u in db.Users on d.UserId equals u.Id
                          join dep in db.Departments on a.DepartmentId equals dep.Id
                          where ids.Contains(a.Id)
                          select new { a.Id, a.LocalDate, Patient = p.FullName, Doctor = u.FullName, Department = dep.Name }).ToListAsync(ct);
        var byAppointment = rows.ToDictionary(r => r.Id);
        return visits.ToDictionary(v => v.Id, v =>
        {
            var r = byAppointment[v.AppointmentId];
            return new Context(r.LocalDate, r.Patient, r.Doctor, r.Department);
        });
    }
}
