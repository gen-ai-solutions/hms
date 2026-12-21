using Hms.Application.Abstractions;
using Hms.Application.Booking;
using Hms.Domain.Appointments;
using Hms.Domain.Audit;
using Hms.Domain.Common;
using Hms.Domain.Visits;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Visits;

/// <summary>Patients reading their own and their family's visit summaries; the desk's follow-up list.</summary>
public interface IPatientVisitService
{
    Task<IReadOnlyList<PatientVisitDto>> ListMineAsync(CancellationToken ct = default);

    Task<PatientVisitDto> GetMineAsync(Guid visitId, CancellationToken ct = default);
}

public interface IFollowUpService
{
    /// <summary>Follow-ups due in a date range (default: overdue and the next 14 days), with whether each is booked.</summary>
    Task<IReadOnlyList<FollowUpDto>> ListAsync(DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default);
}

internal sealed class PatientVisitService(IHmsDbContext db, ICurrentUser currentUser, IAuditLog audit) : IPatientVisitService
{
    public async Task<IReadOnlyList<PatientVisitDto>> ListMineAsync(CancellationToken ct = default)
    {
        var mine = MyPatientIds();
        var visits = await db.Visits.Where(v => v.Status == VisitStatus.Final && mine.Contains(v.PatientId))
            .OrderByDescending(v => v.SignedAt).Take(100).ToListAsync(ct);
        return await VisitMapping.ToPatientDtosAsync(db, visits, ct);
    }

    public async Task<PatientVisitDto> GetMineAsync(Guid visitId, CancellationToken ct = default)
    {
        var mine = MyPatientIds();
        // Drafts are the doctor's work in progress, so they are "not found" until signed.
        var visit = await db.Visits.FirstOrDefaultAsync(v => v.Id == visitId && v.Status == VisitStatus.Final && mine.Contains(v.PatientId), ct)
            ?? throw new NotFoundException("Visit");
        await audit.RecordAsync(AuditAction.View, "Visit", visit.Id.ToString(), null, ct);
        return (await VisitMapping.ToPatientDtosAsync(db, [visit], ct))[0];
    }

    private IQueryable<Guid> MyPatientIds()
    {
        var userId = currentUser.RequiredUserId;
        return db.Patients.Where(p => p.UserId == userId).Select(p => p.Id);
    }
}

internal sealed class FollowUpService(IHmsDbContext db, BookingEngine engine) : IFollowUpService
{
    public async Task<IReadOnlyList<FollowUpDto>> ListAsync(DateOnly? fromDate, DateOnly? toDate, CancellationToken ct = default)
    {
        var start = fromDate ?? engine.Today.AddDays(-30);
        var end = toDate ?? engine.Today.AddDays(14);
        if (end < start || end.DayNumber - start.DayNumber > 366)
        {
            throw new ValidationException("to", "Choose a range of up to a year, ending after it starts.");
        }

        var rows = await (from v in db.Visits
                          join a in db.Appointments on v.AppointmentId equals a.Id
                          where v.Status == VisitStatus.Final && v.FollowUpDate >= start && v.FollowUpDate <= end
                          orderby v.FollowUpDate
                          select new { v.Id, v.PatientId, v.DoctorId, Due = v.FollowUpDate!.Value, a.LocalDate, a.StartsAt }).ToListAsync(ct);
        if (rows.Count == 0) return [];

        // A follow-up counts as booked when the patient has a later, still active appointment with the same doctor.
        var patientIds = rows.Select(r => r.PatientId).Distinct().ToList();
        var doctorIds = rows.Select(r => r.DoctorId).Distinct().ToList();
        var later = await db.Appointments
            .Where(a => patientIds.Contains(a.PatientId) && doctorIds.Contains(a.DoctorId) && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow)
            .Select(a => new { a.Id, a.PatientId, a.DoctorId, a.StartsAt, a.LocalDate }).ToListAsync(ct);
        var patients = await db.Patients.Where(p => patientIds.Contains(p.Id))
            .Select(p => new PatientRef(p.Id, p.FullName, p.MedicalRecordNumber, p.Phone)).ToDictionaryAsync(p => p.Id, ct);
        var doctors = await (from d in db.Doctors
                             join u in db.Users on d.UserId equals u.Id
                             join dep in db.Departments on d.DepartmentId equals dep.Id
                             where doctorIds.Contains(d.Id)
                             select new DoctorRef(d.Id, u.FullName, dep.Name)).ToDictionaryAsync(d => d.Id, ct);
        return [.. rows.Select(r =>
        {
            var booked = later.Where(a => a.PatientId == r.PatientId && a.DoctorId == r.DoctorId && a.StartsAt > r.StartsAt)
                .OrderBy(a => a.StartsAt).FirstOrDefault();
            return new FollowUpDto(r.Id, patients[r.PatientId], doctors[r.DoctorId], r.Due, r.LocalDate, booked?.Id, booked?.LocalDate);
        })];
    }
}
