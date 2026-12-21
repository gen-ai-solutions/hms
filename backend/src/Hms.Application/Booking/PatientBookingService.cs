using Hms.Application.Abstractions;
using Hms.Application.Setup;
using Hms.Domain.Appointments;
using Hms.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Booking;

/// <summary>Booking, cancelling and moving appointments by the patient (for themselves or a family member).</summary>
public interface IPatientBookingService
{
    Task<DoctorSlotsDto> SlotsAsync(Guid doctorId, DateOnly? from, int? days, CancellationToken ct = default);

    Task<IReadOnlyList<AppointmentDto>> ListMineAsync(bool upcoming, CancellationToken ct = default);

    Task<AppointmentDto> BookAsync(BookRequest request, CancellationToken ct = default);

    Task<AppointmentDto> CancelAsync(Guid id, CancelRequest request, CancellationToken ct = default);

    Task<AppointmentDto> RescheduleAsync(Guid id, RescheduleRequest request, CancellationToken ct = default);
}

internal sealed class PatientBookingService(
    IHmsDbContext db,
    ITenantContext tenant,
    ICurrentUser currentUser,
    BookingEngine engine,
    Notifications.PatientMessages messages,
    TimeProvider clock) : IPatientBookingService
{
    /// <summary>One patient may hold this many upcoming appointments at once, so nobody hoards slots.</summary>
    public const int MaxUpcomingPerPatient = 5;

    public Task<DoctorSlotsDto> SlotsAsync(Guid doctorId, DateOnly? from, int? days, CancellationToken ct = default) =>
        engine.SlotsAsync(doctorId, from, days, Booker.Patient, null, ct);

    public async Task<IReadOnlyList<AppointmentDto>> ListMineAsync(bool upcoming, CancellationToken ct = default)
    {
        var mine = MyPatientIds();
        var now = clock.GetUtcNow();
        var q = db.Appointments.Where(a => mine.Contains(a.PatientId));
        q = upcoming
            ? q.Where(a => a.EndsAt > now && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow && a.Status != AppointmentStatus.Completed)
                .OrderBy(a => a.StartsAt)
            : q.Where(a => a.EndsAt <= now || a.Status == AppointmentStatus.Cancelled || a.Status == AppointmentStatus.NoShow || a.Status == AppointmentStatus.Completed)
                .OrderByDescending(a => a.StartsAt);
        return await engine.MapAsync(await q.Take(100).ToListAsync(ct), ct);
    }

    public async Task<AppointmentDto> BookAsync(BookRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await MyPatientIds().AnyAsync(id => id == request.PatientId, ct))
        {
            throw new NotFoundException("Patient");
        }

        var (doctor, _, _) = await engine.BookableDoctorAsync(request.DoctorId, ct);
        var slot = await engine.RequireFreeSlotAsync(doctor, request.StartsAt, Booker.Patient, null, ct);
        var now = clock.GetUtcNow();

        var upcoming = await db.Appointments.CountAsync(a => a.PatientId == request.PatientId && a.StartsAt > now
            && a.Status == AppointmentStatus.Booked, ct);
        if (upcoming >= MaxUpcomingPerPatient)
        {
            throw new BusinessRuleException("too_many_upcoming",
                $"This patient already has {MaxUpcomingPerPatient} upcoming appointments. Cancel one to book another.");
        }

        await EnsureNotAlreadyBookedThatDayAsync(db, request.PatientId, doctor.Id, slot.LocalDate, null, ct);
        await engine.EnsureWithinMonthlyLimitAsync(slot.LocalDate, ct);

        var appointment = Appointment.Book(request.PatientId, doctor.Id, doctor.DepartmentId, slot.StartsAt, slot.EndsAt, slot.LocalDate,
            AppointmentSource.Online, request.Reason, doctor.ConsultationFee, currentUser.RequiredUserId, now);
        db.Appointments.Add(appointment);
        await messages.BookedAsync(appointment, ct);
        await db.SaveChangesAsync(ct);
        return (await engine.MapAsync([appointment], ct))[0];
    }

    public async Task<AppointmentDto> CancelAsync(Guid id, CancelRequest request, CancellationToken ct = default)
    {
        var appointment = await FindMineAsync(id, ct);
        await EnsureBeforeCutoffAsync(appointment, ct);
        appointment.Cancel(currentUser.RequiredUserId, request?.Reason, clock.GetUtcNow());
        await messages.CancelledAsync(appointment, ct);
        await db.SaveChangesAsync(ct);
        return (await engine.MapAsync([appointment], ct))[0];
    }

    public async Task<AppointmentDto> RescheduleAsync(Guid id, RescheduleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var appointment = await FindMineAsync(id, ct);
        await EnsureBeforeCutoffAsync(appointment, ct);
        var (doctor, _, _) = await engine.BookableDoctorAsync(appointment.DoctorId, ct);
        var slot = await engine.RequireFreeSlotAsync(doctor, request.StartsAt, Booker.Patient, appointment.Id, ct);
        await EnsureNotAlreadyBookedThatDayAsync(db, appointment.PatientId, doctor.Id, slot.LocalDate, appointment.Id, ct);
        appointment.Reschedule(slot.StartsAt, slot.EndsAt, slot.LocalDate, clock.GetUtcNow());
        await messages.MovedAsync(appointment, ct);
        await db.SaveChangesAsync(ct);
        return (await engine.MapAsync([appointment], ct))[0];
    }

    /// <summary>One active appointment per patient, doctor and day: a second one is almost always a mistake.</summary>
    internal static async Task EnsureNotAlreadyBookedThatDayAsync(IHmsDbContext db, Guid patientId, Guid doctorId, DateOnly day, Guid? except, CancellationToken ct)
    {
        if (await db.Appointments.AnyAsync(a => a.PatientId == patientId && a.DoctorId == doctorId && a.LocalDate == day && a.Id != except
            && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow, ct))
        {
            throw new ConflictException("already_booked_that_day", "This patient already has an appointment with this doctor that day.");
        }
    }

    private async Task EnsureBeforeCutoffAsync(Appointment appointment, CancellationToken ct)
    {
        var settings = await HospitalSetupService.LoadSettingsAsync(db, tenant, ct);
        if (!appointment.PatientCanChange(clock.GetUtcNow(), TimeSpan.FromMinutes(settings.CancellationCutoffMinutes)))
        {
            throw new BusinessRuleException("too_late_to_change",
                $"Appointments can be changed online until {settings.CancellationCutoffMinutes} minutes before. Please call the front desk.");
        }
    }

    private IQueryable<Guid> MyPatientIds()
    {
        var userId = currentUser.RequiredUserId;
        return db.Patients.Where(p => p.UserId == userId).Select(p => p.Id);
    }

    private async Task<Appointment> FindMineAsync(Guid id, CancellationToken ct)
    {
        var mine = MyPatientIds();
        return await db.Appointments.FirstOrDefaultAsync(a => a.Id == id && mine.Contains(a.PatientId), ct)
            ?? throw new NotFoundException("Appointment");
    }
}
