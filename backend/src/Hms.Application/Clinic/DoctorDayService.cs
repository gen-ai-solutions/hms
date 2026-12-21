using Hms.Application.Abstractions;
using Hms.Application.Booking;
using Hms.Domain.Appointments;
using Hms.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Clinic;

/// <summary>A doctor's own day: the queue in arrival order, calling the next patient, finishing.</summary>
public interface IDoctorDayService
{
    Task<DoctorDayDto> TodayAsync(DateOnly? day, CancellationToken ct = default);

    /// <summary>Calls the waiting patient with the lowest token.</summary>
    Task<AppointmentDto> CallNextAsync(CancellationToken ct = default);

    /// <summary>Calls one patient out of turn (for example an emergency or an elderly patient).</summary>
    Task<AppointmentDto> StartAsync(Guid appointmentId, CancellationToken ct = default);

    Task<AppointmentDto> CompleteAsync(Guid appointmentId, CancellationToken ct = default);
}

internal sealed class DoctorDayService(
    IHmsDbContext db,
    ICurrentUser currentUser,
    BookingEngine engine,
    ClinicDay clinic,
    TimeProvider clock) : IDoctorDayService
{
    public async Task<DoctorDayDto> TodayAsync(DateOnly? day, CancellationToken ct = default) =>
        await clinic.DayAsync(await MyDoctorIdAsync(ct), day ?? engine.Today, ct);

    public async Task<AppointmentDto> CallNextAsync(CancellationToken ct = default)
    {
        var doctorId = await MyDoctorIdAsync(ct);
        var today = engine.Today;
        var next = await db.Appointments
            .Where(a => a.DoctorId == doctorId && a.LocalDate == today && a.Status == AppointmentStatus.CheckedIn)
            .OrderBy(a => a.TokenNumber).FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("queue_empty", "Nobody is waiting.");
        return await StartAsync(next, doctorId, ct);
    }

    public async Task<AppointmentDto> StartAsync(Guid appointmentId, CancellationToken ct = default)
    {
        var doctorId = await MyDoctorIdAsync(ct);
        return await StartAsync(await MineAsync(appointmentId, doctorId, ct), doctorId, ct);
    }

    public async Task<AppointmentDto> CompleteAsync(Guid appointmentId, CancellationToken ct = default)
    {
        var appointment = await MineAsync(appointmentId, await MyDoctorIdAsync(ct), ct);
        appointment.Complete(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return (await engine.MapAsync([appointment], ct))[0];
    }

    private async Task<AppointmentDto> StartAsync(Appointment appointment, Guid doctorId, CancellationToken ct)
    {
        // One patient at a time. The database also refuses a second one (a unique index),
        // which covers two browser tabs pressing "Call next" together.
        if (await db.Appointments.AnyAsync(a => a.DoctorId == doctorId && a.Status == AppointmentStatus.InConsultation && a.Id != appointment.Id, ct))
        {
            throw new ConflictException("finish_current_first", "Finish the patient you are seeing first.");
        }

        if (appointment.LocalDate != engine.Today)
        {
            throw new BusinessRuleException("not_today", "This appointment is not today.");
        }

        appointment.StartConsultation(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return (await engine.MapAsync([appointment], ct))[0];
    }

    private async Task<Appointment> MineAsync(Guid appointmentId, Guid doctorId, CancellationToken ct) =>
        await db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctorId, ct)
            ?? throw new NotFoundException("Appointment");

    private async Task<Guid> MyDoctorIdAsync(CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId;
        return await db.Doctors.Where(d => d.UserId == userId).Select(d => (Guid?)d.Id).FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("no_doctor_profile", "Your doctor profile has not been set up yet. Ask management.");
    }
}
