using Hms.Domain.Common;

namespace Hms.Domain.Appointments;

/// <summary>Where an appointment stands. The allowed moves are in <see cref="AppointmentTransitions"/>.</summary>
public enum AppointmentStatus
{
    Booked,
    CheckedIn,
    InConsultation,
    Completed,
    Cancelled,
    NoShow,
}

/// <summary>How the appointment was made.</summary>
public enum AppointmentSource
{
    /// <summary>The patient booked it themselves.</summary>
    Online,

    /// <summary>The front desk booked it (phone call, at the counter).</summary>
    Desk,

    /// <summary>A walk-in added to today's queue without a slot (Stage 5).</summary>
    WalkIn,
}

public enum FeeStatus
{
    Unpaid,
    Paid,
    Waived,
}

/// <summary>
/// The allowed status changes, in one table so every screen and rule agrees.
/// Booked → CheckedIn → InConsultation → Completed is the normal path. A booked
/// appointment can be cancelled or marked as a no-show; a checked-in patient who
/// leaves before being seen can be cancelled.
/// </summary>
public static class AppointmentTransitions
{
    private static readonly Dictionary<AppointmentStatus, AppointmentStatus[]> Allowed = new()
    {
        [AppointmentStatus.Booked] = [AppointmentStatus.CheckedIn, AppointmentStatus.Cancelled, AppointmentStatus.NoShow],
        [AppointmentStatus.CheckedIn] = [AppointmentStatus.InConsultation, AppointmentStatus.Cancelled],
        [AppointmentStatus.InConsultation] = [AppointmentStatus.Completed],
        [AppointmentStatus.Completed] = [],
        [AppointmentStatus.Cancelled] = [],
        [AppointmentStatus.NoShow] = [],
    };

    public static bool CanMove(AppointmentStatus from, AppointmentStatus to) => Allowed[from].Contains(to);

    public static IReadOnlyList<AppointmentStatus> NextFrom(AppointmentStatus from) => Allowed[from];

    /// <summary>Statuses that still hold the doctor's time.</summary>
    public static bool IsActive(AppointmentStatus status) =>
        status is not (AppointmentStatus.Cancelled or AppointmentStatus.NoShow);
}

/// <summary>
/// One patient seeing one doctor at a time. The database refuses two active
/// appointments for the same doctor, or the same patient, at overlapping times
/// (exclusion constraints), so a slot can never be booked twice, even by two
/// people pressing "Book" in the same millisecond.
/// </summary>
public sealed class Appointment : Entity, IHospitalOwned, IAuditable
{
    private Appointment() { }

    public Guid HospitalId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid DoctorId { get; private set; }

    /// <summary>The doctor's department when booked (kept for reports if the doctor moves).</summary>
    public Guid DepartmentId { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>The day in the hospital's time zone (for day lists and reports).</summary>
    public DateOnly LocalDate { get; private set; }

    public AppointmentStatus Status { get; private set; }

    public AppointmentSource Source { get; private set; }

    public string? Reason { get; private set; }

    /// <summary>The doctor's fee when booked, so a later change does not alter what this patient pays.</summary>
    public decimal Fee { get; private set; }

    public FeeStatus FeeStatus { get; private set; }

    public Guid BookedBy { get; private set; }

    public DateTimeOffset BookedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public Guid? CancelledBy { get; private set; }

    public string? CancellationReason { get; private set; }

    /// <summary>How many times it has been moved to another time.</summary>
    public int RescheduleCount { get; private set; }

    public uint Version { get; private set; }

    public static Appointment Book(
        Guid patientId, Guid doctorId, Guid departmentId, DateTimeOffset startsAt, DateTimeOffset endsAt, DateOnly localDate,
        AppointmentSource source, string? reason, decimal fee, Guid bookedBy, DateTimeOffset now)
    {
        if (endsAt <= startsAt)
        {
            throw new InvalidOperationException("An appointment must end after it starts.");
        }

        if (source != AppointmentSource.WalkIn && startsAt <= now)
        {
            throw new BusinessRuleException("slot_in_past", "This time has already passed. Choose a later time.");
        }

        return new Appointment
        {
            PatientId = patientId,
            DoctorId = doctorId,
            DepartmentId = departmentId,
            StartsAt = startsAt,
            EndsAt = endsAt,
            LocalDate = localDate,
            Status = AppointmentStatus.Booked,
            Source = source,
            Reason = CleanReason(reason),
            Fee = fee,
            FeeStatus = fee == 0 ? FeeStatus.Waived : FeeStatus.Unpaid,
            BookedBy = bookedBy,
            BookedAt = now,
        };
    }

    public bool IsActive => AppointmentTransitions.IsActive(Status);

    /// <summary>Patients may change it only until the hospital's cut-off before it starts.</summary>
    public bool PatientCanChange(DateTimeOffset now, TimeSpan cutoff) => Status == AppointmentStatus.Booked && now <= StartsAt - cutoff;

    public void Cancel(Guid by, string? reason, DateTimeOffset now)
    {
        Move(AppointmentStatus.Cancelled);
        CancelledAt = now;
        CancelledBy = by;
        CancellationReason = CleanReason(reason);
    }

    public void Reschedule(DateTimeOffset startsAt, DateTimeOffset endsAt, DateOnly localDate, DateTimeOffset now)
    {
        if (Status != AppointmentStatus.Booked)
        {
            throw new BusinessRuleException("cannot_reschedule", "Only a booked appointment that has not started can be moved.");
        }

        if (startsAt <= now)
        {
            throw new BusinessRuleException("slot_in_past", "This time has already passed. Choose a later time.");
        }

        if (startsAt == StartsAt)
        {
            throw new BusinessRuleException("same_time", "Choose a different time.");
        }

        StartsAt = startsAt;
        EndsAt = endsAt;
        LocalDate = localDate;
        RescheduleCount++;
    }

    /// <summary>Changes the status, if the move is allowed.</summary>
    public void Move(AppointmentStatus to)
    {
        if (!AppointmentTransitions.CanMove(Status, to))
        {
            throw new BusinessRuleException("invalid_status_change", $"An appointment that is {Status} cannot become {to}.");
        }

        Status = to;
    }

    private static string? CleanReason(string? reason)
    {
        var text = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        return text is { Length: > 300 } ? throw new ValidationException("reason", "Use at most 300 characters.") : text;
    }
}
