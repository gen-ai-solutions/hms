using Hms.Application.Abstractions;
using Hms.Application.Hospitals;
using Hms.Application.Setup;
using Hms.Domain.Appointments;
using Hms.Domain.Common;
using Hms.Domain.Doctors;
using Hms.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Booking;

/// <summary>Who is booking decides which rules apply.</summary>
public enum Booker
{
    /// <summary>A patient: minimum notice, booking window and the cancellation cut-off apply.</summary>
    Patient,

    /// <summary>The front desk: may book at short notice and up to 90 days ahead.</summary>
    Desk,
}

/// <summary>
/// The shared core of booking: free slots, checking a chosen slot, and turning
/// appointments into DTOs. Used by the patient and desk services.
/// </summary>
public sealed class BookingEngine(IHmsDbContext db, ITenantContext tenant, TimeProvider clock)
{
    public const int MaxDaysPerQuery = 14;
    public const int DeskWindowDays = 90;

    public string TimeZoneId => tenant.Hospital!.TimeZoneId;

    public DateOnly Today => HospitalClock.Today(clock, TimeZoneId);

    /// <summary>A doctor patients can book: taking bookings, active account, open department.</summary>
    public async Task<(Doctor Doctor, string Name, string Department)> BookableDoctorAsync(Guid doctorId, CancellationToken ct)
    {
        var row = await (from d in db.Doctors
                         join u in db.Users on d.UserId equals u.Id
                         join dep in db.Departments on d.DepartmentId equals dep.Id
                         where d.Id == doctorId
                         select new { Doctor = d, u.FullName, u.IsActive, Department = dep.Name, DepartmentActive = dep.IsActive })
                        .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Doctor");
        if (!row.Doctor.IsAcceptingBookings || !row.IsActive || !row.DepartmentActive)
        {
            throw new BusinessRuleException("doctor_not_bookable", "This doctor is not taking bookings at the moment.");
        }

        return (row.Doctor, row.FullName, row.Department);
    }

    public async Task<DoctorSlotsDto> SlotsAsync(Guid doctorId, DateOnly? from, int? days, Booker booker, Guid? ignoreAppointmentId, CancellationToken ct)
    {
        var (doctor, name, _) = await BookableDoctorAsync(doctorId, ct);
        var settings = await HospitalSetupService.LoadSettingsAsync(db, tenant, ct);
        var today = Today;
        var start = from is { } f && f > today ? f : today;
        var count = Math.Clamp(days ?? 7, 1, MaxDaysPerQuery);
        var lastAllowed = today.AddDays(booker == Booker.Patient ? settings.BookingWindowDays : DeskWindowDays);
        var end = start.AddDays(count - 1);
        if (end > lastAllowed) end = lastAllowed;

        var slots = start > end ? [] : await FreeSlotsAsync(doctor, start, end, booker, settings.MinimumNoticeMinutes, ignoreAppointmentId, ct);
        var grouped = slots.GroupBy(s => s.LocalDate).ToDictionary(g => g.Key, g => g.ToList());
        var list = new List<DaySlotsDto>();
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            list.Add(new DaySlotsDto(d, [.. (grouped.GetValueOrDefault(d) ?? []).Select(ToDto)]));
        }

        return new DoctorSlotsDto(doctor.Id, name, doctor.SlotMinutes, doctor.ConsultationFee, list);
    }

    /// <summary>Finds the free slot that starts exactly at <paramref name="startsAt"/>, or explains why not.</summary>
    public async Task<Slot> RequireFreeSlotAsync(Doctor doctor, DateTimeOffset startsAt, Booker booker, Guid? ignoreAppointmentId, CancellationToken ct)
    {
        var settings = await HospitalSetupService.LoadSettingsAsync(db, tenant, ct);
        var now = clock.GetUtcNow();
        if (startsAt <= now)
        {
            throw new BusinessRuleException("slot_in_past", "This time has already passed. Choose a later time.");
        }

        var localDate = DateOnly.FromDateTime(HospitalClock.ToLocal(startsAt, TimeZoneId).DateTime);
        var today = Today;
        if (localDate > today.AddDays(booker == Booker.Patient ? settings.BookingWindowDays : DeskWindowDays))
        {
            throw new BusinessRuleException("outside_booking_window",
                $"Appointments can be booked up to {settings.BookingWindowDays} days ahead.");
        }

        if (booker == Booker.Patient && startsAt < now.AddMinutes(settings.MinimumNoticeMinutes))
        {
            throw new BusinessRuleException("too_short_notice",
                $"Online bookings need at least {settings.MinimumNoticeMinutes} minutes' notice. Call the front desk.");
        }

        var slots = await FreeSlotsAsync(doctor, localDate, localDate, booker, settings.MinimumNoticeMinutes, ignoreAppointmentId, ct);
        return slots.FirstOrDefault(s => s.StartsAt == startsAt.ToUniversalTime())
            ?? throw new ConflictException("slot_not_available", "This time is no longer free. Choose another.");
    }

    private async Task<IReadOnlyList<Slot>> FreeSlotsAsync(Doctor doctor, DateOnly from, DateOnly to, Booker booker,
        int minimumNoticeMinutes, Guid? ignoreAppointmentId, CancellationToken ct)
    {
        var zone = HospitalClock.Zone(TimeZoneId);
        // A day on either side covers time zones far from UTC.
        var rangeStart = HospitalClock.ToUtc(from, TimeOnly.MinValue, TimeZoneId).AddDays(-1);
        var rangeEnd = HospitalClock.ToUtc(to.AddDays(1), TimeOnly.MinValue, TimeZoneId).AddDays(1);

        var holidays = (await db.Holidays.Where(h => h.Date >= from && h.Date <= to).Select(h => h.Date).ToListAsync(ct)).ToHashSet();
        var timeOff = await db.TimeOffs
            .Where(t => t.DoctorId == doctor.Id && t.Status == TimeOffStatus.Approved && t.StartsAt < rangeEnd && t.EndsAt > rangeStart)
            .Select(t => new Busy(t.StartsAt, t.EndsAt)).ToListAsync(ct);
        var booked = await db.Appointments
            .Where(a => a.DoctorId == doctor.Id && a.Id != ignoreAppointmentId && a.Source != AppointmentSource.WalkIn
                && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow
                && a.StartsAt < rangeEnd && a.EndsAt > rangeStart)
            .Select(a => new Busy(a.StartsAt, a.EndsAt)).ToListAsync(ct);

        var now = clock.GetUtcNow();
        var earliest = booker == Booker.Patient ? now.AddMinutes(minimumNoticeMinutes) : now;
        return SlotCalculator.FreeSlots(doctor.Schedule, doctor.SlotMinutes, from, to, zone, holidays, [.. timeOff, .. booked], earliest);
    }

    public static SlotDto ToDto(Slot s) => new(s.StartsAt, s.EndsAt, s.LocalDate, s.LocalStart.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Appointments as the screens need them, with patient and doctor names.</summary>
    public async Task<IReadOnlyList<AppointmentDto>> MapAsync(IReadOnlyList<Appointment> appointments, CancellationToken ct)
    {
        var patientIds = appointments.Select(a => a.PatientId).Distinct().ToList();
        var doctorIds = appointments.Select(a => a.DoctorId).Distinct().ToList();
        var patients = await db.Patients.Where(p => patientIds.Contains(p.Id))
            .Select(p => new PatientRef(p.Id, p.FullName, p.MedicalRecordNumber, p.Phone)).ToDictionaryAsync(p => p.Id, ct);
        var doctors = await (from d in db.Doctors
                             join u in db.Users on d.UserId equals u.Id
                             join dep in db.Departments on d.DepartmentId equals dep.Id
                             where doctorIds.Contains(d.Id)
                             select new DoctorRef(d.Id, u.FullName, dep.Name)).ToDictionaryAsync(d => d.Id, ct);
        var settings = await HospitalSetupService.LoadSettingsAsync(db, tenant, ct);
        var cutoff = TimeSpan.FromMinutes(settings.CancellationCutoffMinutes);
        var now = clock.GetUtcNow();

        // For patients waiting in a queue: how many are ahead of them (lower token, still waiting).
        var waiting = appointments.Where(a => a.Status == AppointmentStatus.CheckedIn).ToList();
        var queues = new List<(Guid Doctor, DateOnly Date, int Token)>();
        if (waiting.Count > 0)
        {
            var waitingDoctors = waiting.Select(a => a.DoctorId).Distinct().ToList();
            var waitingDates = waiting.Select(a => a.LocalDate).Distinct().ToList();
            var rows = await db.Appointments
                .Where(a => a.Status == AppointmentStatus.CheckedIn && waitingDoctors.Contains(a.DoctorId) && waitingDates.Contains(a.LocalDate))
                .Select(a => new { a.DoctorId, a.LocalDate, a.TokenNumber }).ToListAsync(ct);
            queues = [.. rows.Select(r => (r.DoctorId, r.LocalDate, r.TokenNumber ?? 0))];
        }

        return [.. appointments.Select(a => new AppointmentDto(
            a.Id, patients[a.PatientId], doctors[a.DoctorId], a.StartsAt, a.EndsAt, a.LocalDate,
            HospitalClock.ToLocal(a.StartsAt, TimeZoneId).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            a.Status, a.Source, a.Reason, a.Fee, a.FeeStatus, a.PatientCanChange(now, cutoff), a.CancellationReason, a.RescheduleCount,
            a.TokenNumber, a.CheckedInAt, a.ConsultationStartedAt, a.CompletedAt, a.PaymentMethod, a.ReceiptNumber, a.FeeNote,
            a.Status == AppointmentStatus.CheckedIn
                ? queues.Count(q => q.Doctor == a.DoctorId && q.Date == a.LocalDate && q.Token < a.TokenNumber)
                : null))];
    }

    /// <summary>The plan's monthly appointment limit, counted per local calendar month.</summary>
    public async Task EnsureWithinMonthlyLimitAsync(DateOnly localDate, CancellationToken ct)
    {
        var id = tenant.RequiredHospitalId;
        var limit = await db.Hospitals.Where(h => h.Id == id).Select(h => h.Limits.MaxMonthlyAppointments).SingleAsync(ct);
        if (limit is null) return;
        var first = new DateOnly(localDate.Year, localDate.Month, 1);
        var next = first.AddMonths(1);
        var count = await db.Appointments.CountAsync(a => a.LocalDate >= first && a.LocalDate < next && a.Status != AppointmentStatus.Cancelled, ct);
        if (count >= limit)
        {
            throw new BusinessRuleException("monthly_limit_reached",
                "The hospital has reached its plan's appointments for this month. Please call the front desk.");
        }
    }
}
