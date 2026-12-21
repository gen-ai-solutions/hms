using Hms.Application.Abstractions;
using Hms.Application.Accounts;
using Hms.Application.Identity;
using Hms.Application.Patients;
using Hms.Domain.Appointments;
using Hms.Domain.Audit;
using Hms.Domain.Common;
using Hms.Domain.Doctors;
using Hms.Domain.Identity;
using Hms.Domain.Patients;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Booking;

/// <summary>
/// The front desk (managers and management): finding and registering patients, booking
/// on their behalf, cancelling and moving appointments, and the day's list.
/// </summary>
public interface IDeskService
{
    Task<IReadOnlyList<AppointmentDto>> ListDayAsync(DateOnly? day, Guid? doctorId, Guid? departmentId, AppointmentStatus? status, CancellationToken ct = default);

    Task<IReadOnlyList<PatientRef>> SearchPatientsAsync(string? search, CancellationToken ct = default);

    Task<PatientProfile> RegisterPatientAsync(RegisterDeskPatientRequest request, CancellationToken ct = default);

    Task<PatientProfile> GetPatientAsync(Guid id, CancellationToken ct = default);

    Task<PatientProfile> UpdatePatientAsync(Guid id, UpdatePatientRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<AppointmentDto>> ListPatientAppointmentsAsync(Guid patientId, CancellationToken ct = default);

    Task<PatientPasswordReset> ResetPatientPasswordAsync(Guid patientId, CancellationToken ct = default);

    Task<PatientPasswordReset> GiveOnlineAccessAsync(Guid patientId, CancellationToken ct = default);

    Task<DoctorSlotsDto> SlotsAsync(Guid doctorId, DateOnly? from, int? days, CancellationToken ct = default);

    Task<AppointmentDto> BookAsync(BookRequest request, CancellationToken ct = default);

    Task<AppointmentDto> CancelAsync(Guid id, CancelRequest request, CancellationToken ct = default);

    Task<AppointmentDto> RescheduleAsync(Guid id, RescheduleRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<AttentionItem>> NeedsAttentionAsync(CancellationToken ct = default);
}

internal sealed class DeskService(
    IHmsDbContext db,
    ICurrentUser currentUser,
    BookingEngine engine,
    IHospitalCounters counters,
    PatientProfileUpdater updater,
    UserManager<ApplicationUser> users,
    ITemporaryPasswordGenerator passwords,
    ISessionRevoker sessions,
    IAuditLog audit,
    Notifications.PatientMessages messages,
    TimeProvider clock) : IDeskService
{
    public async Task<IReadOnlyList<AppointmentDto>> ListDayAsync(DateOnly? day, Guid? doctorId, Guid? departmentId, AppointmentStatus? status, CancellationToken ct = default)
    {
        var date = day ?? engine.Today;
        var q = db.Appointments.Where(a => a.LocalDate == date);
        if (doctorId is { } d) q = q.Where(a => a.DoctorId == d);
        if (departmentId is { } dep) q = q.Where(a => a.DepartmentId == dep);
        if (status is { } s) q = q.Where(a => a.Status == s);
        return await engine.MapAsync(await q.OrderBy(a => a.StartsAt).ToListAsync(ct), ct);
    }

    public async Task<IReadOnlyList<PatientRef>> SearchPatientsAsync(string? search, CancellationToken ct = default)
    {
        var term = (search ?? string.Empty).Trim();
        if (term.Length < 3)
        {
            throw new ValidationException("search", "Enter at least 3 letters or digits of a name, phone number or record number.");
        }

        var lower = term.ToLowerInvariant();
        var digits = new string(term.Where(char.IsDigit).ToArray());
        // 0300 1234567 and +923001234567 are the same number: compare the last 10 digits.
        var phoneTail = digits.Length >= 10 ? digits[^10..] : digits;
        var mrn = lower.StartsWith("mrn", StringComparison.Ordinal) ? lower.ToUpperInvariant() : null;
        return await db.Patients
            .Where(p => p.FullName.ToLower().Contains(lower)
                || (phoneTail.Length >= 4 && p.Phone.Contains(phoneTail))
                || (mrn != null && p.MedicalRecordNumber.StartsWith(mrn))
                || (digits.Length >= 3 && p.MedicalRecordNumber.EndsWith(digits)))
            .OrderBy(p => p.FullName).Take(25)
            .Select(p => new PatientRef(p.Id, p.FullName, p.MedicalRecordNumber, p.Phone))
            .ToListAsync(ct);
    }

    public async Task<PatientProfile> RegisterPatientAsync(RegisterDeskPatientRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new Dictionary<string, string[]>();
        if (request.DateOfBirth is null) errors["dateOfBirth"] = ["Enter the date of birth."];
        if (request.Sex is null) errors["sex"] = ["Choose an option."];
        if (errors.Count > 0) throw new ValidationException(errors);

        var phone = PhoneNumber.Parse(request.Phone);
        var name = request.FullName?.Trim() ?? string.Empty;
        // The commonest desk mistake is registering the same person twice.
        var lowerName = name.ToLower();
        if (await db.Patients.AnyAsync(p => p.Phone == phone.Value && p.DateOfBirth == request.DateOfBirth && p.FullName.ToLower() == lowerName, ct))
        {
            throw new ConflictException("patient_exists", "This patient is already registered. Search by phone number to find them.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var mrn = await MedicalRecordNumbers.NextAsync(counters, ct);
        var patient = Patient.Create(mrn, null, false, name, phone, request.DateOfBirth!.Value, request.Sex!.Value, clock.GetUtcNow());
        patient.UpdateDetails(name, phone, request.Email, request.DateOfBirth!.Value, request.Sex!.Value, null, clock.GetUtcNow());
        db.Patients.Add(patient);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return patient.ToProfile(engine.Today);
    }

    public async Task<PatientProfile> GetPatientAsync(Guid id, CancellationToken ct = default)
    {
        var patient = await FindPatientAsync(id, ct);
        await audit.RecordAsync(AuditAction.View, nameof(Patient), patient.Id.ToString(), ct: ct);
        return patient.ToProfile(engine.Today);
    }

    public async Task<PatientProfile> UpdatePatientAsync(Guid id, UpdatePatientRequest request, CancellationToken ct = default)
    {
        var patient = await FindPatientAsync(id, ct);
        updater.Apply(patient, request);
        await db.SaveChangesAsync(ct);
        return patient.ToProfile(engine.Today);
    }

    public async Task<IReadOnlyList<AppointmentDto>> ListPatientAppointmentsAsync(Guid patientId, CancellationToken ct = default)
    {
        await FindPatientAsync(patientId, ct);
        var rows = await db.Appointments.Where(a => a.PatientId == patientId).OrderByDescending(a => a.StartsAt).Take(50).ToListAsync(ct);
        return await engine.MapAsync(rows, ct);
    }

    public async Task<PatientPasswordReset> ResetPatientPasswordAsync(Guid patientId, CancellationToken ct = default)
    {
        var patient = await FindPatientAsync(patientId, ct);
        var user = patient.UserId is { } uid && patient.IsAccountHolder
            ? await db.Users.FirstOrDefaultAsync(u => u.Id == uid && u.Role == UserRole.Patient, ct)
            : null;
        if (user is null)
        {
            throw new BusinessRuleException("no_patient_account", "This record has no login of its own. The account holder's record has it.");
        }

        var temporary = passwords.Generate();
        var token = await users.GeneratePasswordResetTokenAsync(user);
        IdentityErrors.ThrowIfFailed(await users.ResetPasswordAsync(user, token, temporary));
        user.MustChangePassword = true;
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        IdentityErrors.ThrowIfFailed(await users.UpdateAsync(user));
        // The patient is at the desk in person, usually because they lost their phone as well:
        // two-step login goes off with the old password, and they can set it up again.
        if (user.TwoFactorEnabled)
        {
            IdentityErrors.ThrowIfFailed(await users.SetTwoFactorEnabledAsync(user, false));
            IdentityErrors.ThrowIfFailed(await users.ResetAuthenticatorKeyAsync(user));
            await audit.RecordAsync(AuditAction.TwoStepDisabled, "User", user.Id.ToString(), new { method = "desk" }, ct);
        }

        await sessions.EndAllForUserAsync(user.Id, "password_reset", ct: ct);
        await audit.RecordAsync(AuditAction.PasswordReset, "User", user.Id.ToString(), new { method = "desk" }, ct);
        return new PatientPasswordReset(temporary);
    }

    /// <summary>
    /// Gives a record that the desk registered its own login, with a temporary password handed over
    /// in person. Sign-up does not attach itself to such records: anyone who knew a patient's phone
    /// number and date of birth could otherwise claim their record, so the desk checks who is there.
    /// </summary>
    public async Task<PatientPasswordReset> GiveOnlineAccessAsync(Guid patientId, CancellationToken ct = default)
    {
        var patient = await FindPatientAsync(patientId, ct);
        if (patient.UserId is not null)
        {
            throw new ConflictException("patient_has_login", patient.IsAccountHolder
                ? "This patient already has online access. Reset the password instead."
                : "This record is part of a family account. The account holder can see it online.");
        }

        var phone = PhoneNumber.ParseMobile(patient.Phone);
        var now = clock.GetUtcNow();
        var temporary = passwords.Generate();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var user = ApplicationUser.Create(patient.HospitalId, UserRole.Patient, phone, patient.FullName, now);
        user.Email = patient.Email;
        user.MustChangePassword = true;
        IdentityErrors.ThrowIfFailed(await users.CreateAsync(user, temporary));
        patient.LinkToAccount(user.Id, isAccountHolder: true, now);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new PatientPasswordReset(temporary);
    }

    public Task<DoctorSlotsDto> SlotsAsync(Guid doctorId, DateOnly? from, int? days, CancellationToken ct = default) =>
        engine.SlotsAsync(doctorId, from, days, Booker.Desk, null, ct);

    public async Task<AppointmentDto> BookAsync(BookRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await FindPatientAsync(request.PatientId, ct);
        var (doctor, _, _) = await engine.BookableDoctorAsync(request.DoctorId, ct);
        var slot = await engine.RequireFreeSlotAsync(doctor, request.StartsAt, Booker.Desk, null, ct);
        await PatientBookingService.EnsureNotAlreadyBookedThatDayAsync(db, request.PatientId, doctor.Id, slot.LocalDate, null, ct);
        await engine.EnsureWithinMonthlyLimitAsync(slot.LocalDate, ct);
        var appointment = Appointment.Book(request.PatientId, doctor.Id, doctor.DepartmentId, slot.StartsAt, slot.EndsAt, slot.LocalDate,
            AppointmentSource.Desk, request.Reason, doctor.ConsultationFee, currentUser.RequiredUserId, clock.GetUtcNow());
        db.Appointments.Add(appointment);
        await messages.BookedAsync(appointment, ct);
        await db.SaveChangesAsync(ct);
        return (await engine.MapAsync([appointment], ct))[0];
    }

    public async Task<AppointmentDto> CancelAsync(Guid id, CancelRequest request, CancellationToken ct = default)
    {
        var appointment = await FindAppointmentAsync(id, ct);
        if (string.IsNullOrWhiteSpace(request?.Reason))
        {
            throw new ValidationException("reason", "Say why, for example \"patient called to cancel\" or \"doctor on leave\".");
        }

        appointment.Cancel(currentUser.RequiredUserId, request.Reason, clock.GetUtcNow());
        await messages.CancelledAsync(appointment, ct);
        await db.SaveChangesAsync(ct);
        return (await engine.MapAsync([appointment], ct))[0];
    }

    public async Task<AppointmentDto> RescheduleAsync(Guid id, RescheduleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var appointment = await FindAppointmentAsync(id, ct);
        var (doctor, _, _) = await engine.BookableDoctorAsync(appointment.DoctorId, ct);
        var slot = await engine.RequireFreeSlotAsync(doctor, request.StartsAt, Booker.Desk, appointment.Id, ct);
        await PatientBookingService.EnsureNotAlreadyBookedThatDayAsync(db, appointment.PatientId, doctor.Id, slot.LocalDate, appointment.Id, ct);
        appointment.Reschedule(slot.StartsAt, slot.EndsAt, slot.LocalDate, clock.GetUtcNow());
        await messages.MovedAsync(appointment, ct);
        await db.SaveChangesAsync(ct);
        return (await engine.MapAsync([appointment], ct))[0];
    }

    public async Task<IReadOnlyList<AttentionItem>> NeedsAttentionAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var upcoming = await db.Appointments.Where(a => a.Status == AppointmentStatus.Booked && a.StartsAt > now)
            .OrderBy(a => a.StartsAt).Take(500).ToListAsync(ct);
        if (upcoming.Count == 0) return [];

        var doctorIds = upcoming.Select(a => a.DoctorId).Distinct().ToList();
        var last = upcoming.Max(a => a.EndsAt);
        var timeOff = await db.TimeOffs.Where(t => doctorIds.Contains(t.DoctorId) && t.Status == TimeOffStatus.Approved && t.EndsAt > now && t.StartsAt < last)
            .ToListAsync(ct);
        var days = upcoming.Select(a => a.LocalDate).Distinct().ToList();
        var holidays = await db.Holidays.Where(h => days.Contains(h.Date)).ToDictionaryAsync(h => h.Date, h => h.Name, ct);
        var stopped = (await (from d in db.Doctors
                              join u in db.Users on d.UserId equals u.Id
                              where doctorIds.Contains(d.Id) && (!d.IsAcceptingBookings || !u.IsActive)
                              select d.Id).ToListAsync(ct)).ToHashSet();

        var problems = new List<(Appointment Appointment, string Problem)>();
        foreach (var a in upcoming)
        {
            if (timeOff.Any(t => t.DoctorId == a.DoctorId && t.Overlaps(a.StartsAt, a.EndsAt)))
                problems.Add((a, "The doctor is on approved time off."));
            else if (holidays.TryGetValue(a.LocalDate, out var holiday))
                problems.Add((a, $"The hospital is closed for {holiday}."));
            else if (stopped.Contains(a.DoctorId))
                problems.Add((a, "The doctor is no longer taking bookings."));
        }

        var mapped = await engine.MapAsync([.. problems.Select(p => p.Appointment)], ct);
        return [.. mapped.Select((m, i) => new AttentionItem(m, problems[i].Problem))];
    }

    private async Task<Patient> FindPatientAsync(Guid id, CancellationToken ct) =>
        await db.Patients.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Patient");

    private async Task<Appointment> FindAppointmentAsync(Guid id, CancellationToken ct) =>
        await db.Appointments.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Appointment");
}
