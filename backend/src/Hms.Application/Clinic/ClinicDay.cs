using Hms.Application.Abstractions;
using Hms.Application.Booking;
using Hms.Domain.Appointments;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Clinic;

/// <summary>Shared pieces of the clinic day: tokens, receipts and building a doctor's day.</summary>
public sealed class ClinicDay(IHmsDbContext db, IHospitalCounters counters, BookingEngine engine)
{
    /// <summary>
    /// The next token for a doctor on a day. Uses the hospital's atomic counter, so two desks
    /// checking patients in at the same moment get different numbers; a unique index backs it up.
    /// </summary>
    public async Task<int> NextTokenAsync(Guid doctorId, DateOnly date, CancellationToken ct) =>
        checked((int)await counters.NextAsync(
            $"token:{doctorId:N}:{date.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture)}", ct));

    public async Task<string> NextReceiptAsync(CancellationToken ct) =>
        $"RCT-{(await counters.NextAsync("receipt", ct)).ToString("D6", System.Globalization.CultureInfo.InvariantCulture)}";

    public async Task<DoctorDayDto> DayAsync(Guid doctorId, DateOnly date, CancellationToken ct)
    {
        var rows = await db.Appointments
            .Where(a => a.DoctorId == doctorId && a.LocalDate == date && a.Status != AppointmentStatus.Cancelled)
            .ToListAsync(ct);
        var mapped = (await engine.MapAsync(rows, ct)).ToDictionary(a => a.Id);
        AppointmentDto Map(Appointment a) => mapped[a.Id];

        var doctor = await DoctorRefAsync(doctorId, ct);
        var waits = rows.Where(a => a.CheckedInAt is not null && a.ConsultationStartedAt is not null)
            .Select(a => (a.ConsultationStartedAt!.Value - a.CheckedInAt!.Value).TotalMinutes).ToList();
        return new DoctorDayDto(
            doctor,
            date,
            rows.Where(a => a.Status == AppointmentStatus.InConsultation).Select(Map).FirstOrDefault(),
            [.. rows.Where(a => a.Status == AppointmentStatus.CheckedIn).OrderBy(a => a.TokenNumber).Select(Map)],
            [.. rows.Where(a => a.Status == AppointmentStatus.Booked).OrderBy(a => a.StartsAt).Select(Map)],
            [.. rows.Where(a => a.Status is AppointmentStatus.Completed or AppointmentStatus.NoShow)
                .OrderBy(a => a.CompletedAt ?? a.NoShowAt).Select(Map)],
            waits.Count == 0 ? 0 : (int)Math.Round(waits.Average()));
    }

    private async Task<DoctorRef> DoctorRefAsync(Guid doctorId, CancellationToken ct) =>
        await (from d in db.Doctors
               join u in db.Users on d.UserId equals u.Id
               join dep in db.Departments on d.DepartmentId equals dep.Id
               where d.Id == doctorId
               select new DoctorRef(d.Id, u.FullName, dep.Name)).SingleAsync(ct);
}
