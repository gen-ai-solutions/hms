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

/// <summary>How a fee was paid at the desk.</summary>
public enum PaymentMethod
{
    Cash,
    Card,
    BankTransfer,
    MobileWallet,
}

/// <summary>
/// The allowed status changes, in one table so every screen and rule agrees.
/// Booked → CheckedIn → InConsultation → Completed is the normal path. A booked
/// appointment can be cancelled or marked as a no-show; a checked-in patient who
/// leaves before being seen can be cancelled; a check-in made by mistake can be
/// undone (back to Booked) before the doctor calls the patient.
/// </summary>
public static class AppointmentTransitions
{
    private static readonly Dictionary<AppointmentStatus, AppointmentStatus[]> Allowed = new()
    {
        [AppointmentStatus.Booked] = [AppointmentStatus.CheckedIn, AppointmentStatus.Cancelled, AppointmentStatus.NoShow],
        [AppointmentStatus.CheckedIn] = [AppointmentStatus.InConsultation, AppointmentStatus.Cancelled, AppointmentStatus.Booked],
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

    /// <summary>The patient's number in this doctor's queue that day, given in arrival order at check-in.</summary>
    public int? TokenNumber { get; private set; }

    public DateTimeOffset? CheckedInAt { get; private set; }

    public Guid? CheckedInBy { get; private set; }

    public DateTimeOffset? ConsultationStartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset? NoShowAt { get; private set; }

    public PaymentMethod? PaymentMethod { get; private set; }

    /// <summary>The desk receipt, for example RCT-000042, when the fee was paid.</summary>
    public string? ReceiptNumber { get; private set; }

    public DateTimeOffset? FeeSettledAt { get; private set; }

    public Guid? FeeSettledBy { get; private set; }

    /// <summary>Why a fee was waived (staff, hardship, follow-up at no charge).</summary>
    public string? FeeNote { get; private set; }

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

    /// <summary>
    /// A walk-in: added straight to today's queue at the desk, with no slot. Its start is the
    /// arrival time and its end one appointment length later, for reports; walk-ins are left out
    /// of the no-double-booking constraints because they wait in the queue instead of taking a slot.
    /// </summary>
    public static Appointment WalkIn(
        Guid patientId, Guid doctorId, Guid departmentId, DateOnly localDate, int slotMinutes, string? reason,
        decimal fee, int tokenNumber, Guid by, DateTimeOffset now)
    {
        var appointment = Book(patientId, doctorId, departmentId, now, now.AddMinutes(slotMinutes), localDate,
            AppointmentSource.WalkIn, reason, fee, by, now);
        appointment.CheckIn(tokenNumber, by, now);
        return appointment;
    }

    public bool IsActive => AppointmentTransitions.IsActive(Status);

    /// <summary>The patient has arrived: they get a token and join the doctor's queue.</summary>
    public void CheckIn(int tokenNumber, Guid by, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tokenNumber);
        Move(AppointmentStatus.CheckedIn);
        TokenNumber = tokenNumber;
        CheckedInAt = now;
        CheckedInBy = by;
    }

    /// <summary>A check-in made by mistake (wrong patient, wrong doctor), before the doctor calls them.</summary>
    public void UndoCheckIn()
    {
        if (Source == AppointmentSource.WalkIn)
        {
            throw new BusinessRuleException("walk_in_undo", "A walk-in has no booking to go back to. Cancel it instead.");
        }

        Move(AppointmentStatus.Booked);
        TokenNumber = null;
        CheckedInAt = null;
        CheckedInBy = null;
    }

    public void StartConsultation(DateTimeOffset now)
    {
        Move(AppointmentStatus.InConsultation);
        ConsultationStartedAt = now;
    }

    public void Complete(DateTimeOffset now)
    {
        Move(AppointmentStatus.Completed);
        CompletedAt = now;
    }

    /// <summary>The patient did not come. Only once the appointment's time has ended, so nobody is marked early.</summary>
    public void MarkNoShow(DateTimeOffset now)
    {
        if (Status == AppointmentStatus.Booked && now < EndsAt)
        {
            throw new BusinessRuleException("too_early_for_no_show", "A patient can be marked as not coming only after their appointment time has ended.");
        }

        Move(AppointmentStatus.NoShow);
        NoShowAt = now;
    }

    /// <summary>Records the fee as paid at the desk, with how and the receipt number.</summary>
    public void RecordPayment(PaymentMethod method, string receiptNumber, Guid by, DateTimeOffset now)
    {
        EnsureFeeCanBeSettled();
        FeeStatus = FeeStatus.Paid;
        PaymentMethod = method;
        ReceiptNumber = receiptNumber;
        FeeSettledAt = now;
        FeeSettledBy = by;
        FeeNote = null;
    }

    /// <summary>No charge for this visit, with the reason kept for the audit log and reports.</summary>
    public void WaiveFee(string reason, Guid by, DateTimeOffset now)
    {
        EnsureFeeCanBeSettled();
        var note = CleanReason(reason) ?? throw new ValidationException("note", "Say why the fee is waived.");
        FeeStatus = FeeStatus.Waived;
        FeeNote = note;
        FeeSettledAt = now;
        FeeSettledBy = by;
    }

    /// <summary>Refuses settling a fee twice, or for a cancelled or missed appointment, without changing anything.</summary>
    public void EnsureFeeCanBeSettled()
    {
        if (FeeStatus != FeeStatus.Unpaid)
        {
            throw new BusinessRuleException("fee_already_settled", FeeStatus == FeeStatus.Paid
                ? $"This fee was already paid (receipt {ReceiptNumber})."
                : "This fee was already waived.");
        }

        if (Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
        {
            throw new BusinessRuleException("appointment_closed", "This appointment was cancelled or missed, so there is no fee to take.");
        }
    }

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
        EnsureCanMove(to);
        Status = to;
    }

    /// <summary>Refuses a status change that the table does not allow, without changing anything.</summary>
    public void EnsureCanMove(AppointmentStatus to)
    {
        if (!AppointmentTransitions.CanMove(Status, to))
        {
            throw new BusinessRuleException("invalid_status_change", $"An appointment that is {Status} cannot become {to}.");
        }
    }

    private static string? CleanReason(string? reason)
    {
        var text = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        return text is { Length: > 300 } ? throw new ValidationException("reason", "Use at most 300 characters.") : text;
    }
}
