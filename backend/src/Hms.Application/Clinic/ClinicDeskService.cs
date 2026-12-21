using Hms.Application.Abstractions;
using Hms.Application.Booking;
using Hms.Application.Hospitals;
using Hms.Domain.Appointments;
using Hms.Domain.Common;
using Hms.Domain.Doctors;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Clinic;

/// <summary>The front desk on the day: check-in, walk-ins, fees, no-shows and the live queues.</summary>
public interface IClinicDeskService
{
    Task<AppointmentDto> CheckInAsync(Guid appointmentId, CheckInRequest request, CancellationToken ct = default);

    Task<AppointmentDto> UndoCheckInAsync(Guid appointmentId, CancellationToken ct = default);

    Task<AppointmentDto> WalkInAsync(WalkInRequest request, CancellationToken ct = default);

    Task<AppointmentDto> MarkNoShowAsync(Guid appointmentId, CancellationToken ct = default);

    /// <summary>Marks every booked appointment of today whose time has ended as a no-show.</summary>
    Task<NoShowSweepResult> MarkRemainingNoShowsAsync(CancellationToken ct = default);

    Task<AppointmentDto> RecordPaymentAsync(Guid appointmentId, PaymentRequest request, CancellationToken ct = default);

    Task<AppointmentDto> WaiveFeeAsync(Guid appointmentId, WaiveFeeRequest request, CancellationToken ct = default);

    /// <summary>Today's queues for every doctor who has patients today, optionally one department.</summary>
    Task<IReadOnlyList<DoctorDayDto>> QueuesAsync(Guid? departmentId, CancellationToken ct = default);

    /// <summary>The waiting-room screen: token numbers only.</summary>
    Task<IReadOnlyList<QueueBoardEntry>> BoardAsync(Guid? departmentId, CancellationToken ct = default);
}

internal sealed class ClinicDeskService(
    IHmsDbContext db,
    ICurrentUser currentUser,
    BookingEngine engine,
    ClinicDay day,
    Notifications.PatientMessages messages,
    TimeProvider clock) : IClinicDeskService
{
    public async Task<AppointmentDto> CheckInAsync(Guid appointmentId, CheckInRequest request, CancellationToken ct = default)
    {
        var appointment = await FindAsync(appointmentId, ct);
        if (appointment.LocalDate != engine.Today)
        {
            throw new BusinessRuleException("not_today", appointment.LocalDate > engine.Today
                ? "This appointment is on another day. Move it to today first, or add the patient as a walk-in."
                : "This appointment was on an earlier day.");
        }

        var now = clock.GetUtcNow();
        var by = currentUser.RequiredUserId;
        // The status check comes before taking a token, so a mistaken second press does not use one up.
        appointment.EnsureCanMove(AppointmentStatus.CheckedIn);

        appointment.CheckIn(await day.NextTokenAsync(appointment.DoctorId, appointment.LocalDate, ct), by, now);
        if (request?.PayWith is { } method && appointment.FeeStatus == FeeStatus.Unpaid)
        {
            appointment.RecordPayment(method, await day.NextReceiptAsync(ct), by, now);
        }

        await messages.AppointmentClosedAsync(appointment.Id, ct);
        await db.SaveChangesAsync(ct);
        return await MapAsync(appointment, ct);
    }

    public async Task<AppointmentDto> UndoCheckInAsync(Guid appointmentId, CancellationToken ct = default)
    {
        var appointment = await FindAsync(appointmentId, ct);
        appointment.UndoCheckIn();
        await db.SaveChangesAsync(ct);
        return await MapAsync(appointment, ct);
    }

    public async Task<AppointmentDto> WalkInAsync(WalkInRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        _ = await db.Patients.FirstOrDefaultAsync(p => p.Id == request.PatientId, ct) ?? throw new NotFoundException("Patient");
        var (doctor, _, _) = await engine.BookableDoctorAsync(request.DoctorId, ct);
        var today = engine.Today;
        var now = clock.GetUtcNow();
        await EnsureDoctorWorkingTodayAsync(doctor, today, now, ct);
        await PatientBookingService.EnsureNotAlreadyBookedThatDayAsync(db, request.PatientId, doctor.Id, today, null, ct);
        await engine.EnsureWithinMonthlyLimitAsync(today, ct);

        var by = currentUser.RequiredUserId;
        var token = await day.NextTokenAsync(doctor.Id, today, ct);
        var appointment = Appointment.WalkIn(request.PatientId, doctor.Id, doctor.DepartmentId, today, doctor.SlotMinutes,
            request.Reason, doctor.ConsultationFee, token, by, now);
        if (request.PayWith is { } method && appointment.FeeStatus == FeeStatus.Unpaid)
        {
            appointment.RecordPayment(method, await day.NextReceiptAsync(ct), by, now);
        }

        db.Appointments.Add(appointment);
        await db.SaveChangesAsync(ct);
        return await MapAsync(appointment, ct);
    }

    public async Task<AppointmentDto> MarkNoShowAsync(Guid appointmentId, CancellationToken ct = default)
    {
        var appointment = await FindAsync(appointmentId, ct);
        appointment.MarkNoShow(clock.GetUtcNow());
        await messages.AppointmentClosedAsync(appointment.Id, ct);
        await db.SaveChangesAsync(ct);
        return await MapAsync(appointment, ct);
    }

    public async Task<NoShowSweepResult> MarkRemainingNoShowsAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var today = engine.Today;
        var missed = await db.Appointments
            .Where(a => a.LocalDate == today && a.Status == AppointmentStatus.Booked && a.EndsAt <= now)
            .ToListAsync(ct);
        foreach (var a in missed)
        {
            a.MarkNoShow(now);
            await messages.AppointmentClosedAsync(a.Id, ct);
        }

        await db.SaveChangesAsync(ct);
        return new NoShowSweepResult(missed.Count);
    }

    public async Task<AppointmentDto> RecordPaymentAsync(Guid appointmentId, PaymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var appointment = await FindAsync(appointmentId, ct);
        // Checked before taking a receipt number, so a refused payment does not leave a gap in the receipts.
        appointment.EnsureFeeCanBeSettled();

        appointment.RecordPayment(request.Method, await day.NextReceiptAsync(ct), currentUser.RequiredUserId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await MapAsync(appointment, ct);
    }

    public async Task<AppointmentDto> WaiveFeeAsync(Guid appointmentId, WaiveFeeRequest request, CancellationToken ct = default)
    {
        var appointment = await FindAsync(appointmentId, ct);
        appointment.WaiveFee(request?.Note ?? string.Empty, currentUser.RequiredUserId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return await MapAsync(appointment, ct);
    }

    public async Task<IReadOnlyList<DoctorDayDto>> QueuesAsync(Guid? departmentId, CancellationToken ct = default)
    {
        var today = engine.Today;
        var q = db.Appointments.Where(a => a.LocalDate == today && a.Status != AppointmentStatus.Cancelled);
        if (departmentId is { } dep) q = q.Where(a => a.DepartmentId == dep);
        var doctorIds = await q.Select(a => a.DoctorId).Distinct().ToListAsync(ct);
        var days = new List<DoctorDayDto>();
        foreach (var id in doctorIds)
        {
            days.Add(await day.DayAsync(id, today, ct));
        }

        return [.. days.OrderBy(d => d.Doctor.DepartmentName).ThenBy(d => d.Doctor.FullName)];
    }

    public async Task<IReadOnlyList<QueueBoardEntry>> BoardAsync(Guid? departmentId, CancellationToken ct = default)
    {
        var today = engine.Today;
        var q = db.Appointments.Where(a => a.LocalDate == today
            && (a.Status == AppointmentStatus.CheckedIn || a.Status == AppointmentStatus.InConsultation));
        if (departmentId is { } only) q = q.Where(a => a.DepartmentId == only);
        var rows = await (from a in q
                          join d in db.Doctors on a.DoctorId equals d.Id
                          join u in db.Users on d.UserId equals u.Id
                          join dep in db.Departments on d.DepartmentId equals dep.Id
                          select new { a.DoctorId, u.FullName, Department = dep.Name, a.Status, a.TokenNumber }).ToListAsync(ct);
        return [.. rows.GroupBy(r => new { r.DoctorId, r.FullName, r.Department })
            .Select(g =>
            {
                var waiting = g.Where(r => r.Status == AppointmentStatus.CheckedIn).Select(r => r.TokenNumber ?? 0).Order().ToList();
                return new QueueBoardEntry(g.Key.DoctorId, g.Key.FullName, g.Key.Department,
                    g.FirstOrDefault(r => r.Status == AppointmentStatus.InConsultation)?.TokenNumber,
                    [.. waiting.Take(3)], waiting.Count);
            })
            .OrderBy(e => e.DepartmentName).ThenBy(e => e.DoctorName)];
    }

    /// <summary>A walk-in only makes sense on a day the doctor is in: open, a session today, not away right now.</summary>
    private async Task EnsureDoctorWorkingTodayAsync(Doctor doctor, DateOnly today, DateTimeOffset now, CancellationToken ct)
    {
        if (await db.Holidays.AnyAsync(h => h.Date == today, ct))
        {
            throw new BusinessRuleException("hospital_closed", "The hospital is closed today for a holiday.");
        }

        if (!doctor.Schedule.Any(s => s.Day == today.DayOfWeek))
        {
            throw new BusinessRuleException("doctor_not_working_today", "This doctor has no clinic today.");
        }

        if (await db.TimeOffs.AnyAsync(t => t.DoctorId == doctor.Id && t.Status == TimeOffStatus.Approved && t.StartsAt <= now && t.EndsAt > now, ct))
        {
            throw new BusinessRuleException("doctor_away", "This doctor is on time off right now.");
        }
    }

    private async Task<Appointment> FindAsync(Guid id, CancellationToken ct) =>
        await db.Appointments.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Appointment");

    private async Task<AppointmentDto> MapAsync(Appointment appointment, CancellationToken ct) =>
        (await engine.MapAsync([appointment], ct))[0];
}
