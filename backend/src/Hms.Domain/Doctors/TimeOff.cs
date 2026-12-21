using Hms.Domain.Common;

namespace Hms.Domain.Doctors;

public enum TimeOffStatus
{
    Requested,
    Approved,
    Declined,
    Cancelled,
}

/// <summary>
/// A period a doctor is away. Doctors request it; a manager of their department or
/// management approves or declines it. Time off entered by a manager is approved at once.
/// Approved time off removes the doctor's slots in that period (Stage 4).
/// </summary>
public sealed class TimeOff : Entity, IHospitalOwned, IAuditable
{
    private TimeOff() { }

    private TimeOff(Guid doctorId, DateTimeOffset startsAt, DateTimeOffset endsAt, DateOnly startDate, DateOnly endDate,
        bool allDay, string? reason, Guid requestedBy, DateTimeOffset now)
    {
        if (endsAt <= startsAt)
        {
            throw new ValidationException("endDate", "The end must be after the start.");
        }

        if (endsAt - startsAt > TimeSpan.FromDays(366))
        {
            throw new ValidationException("endDate", "Time off can be at most a year at a time.");
        }

        if (endsAt <= now)
        {
            throw new ValidationException("endDate", "This time is already in the past.");
        }

        var text = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (text is { Length: > 300 })
        {
            throw new ValidationException("reason", "Use at most 300 characters.");
        }

        DoctorId = doctorId;
        StartsAt = startsAt;
        EndsAt = endsAt;
        StartDate = startDate;
        EndDate = endDate;
        AllDay = allDay;
        Reason = text;
        RequestedBy = requestedBy;
        RequestedAt = now;
        Status = TimeOffStatus.Requested;
    }

    public Guid HospitalId { get; private set; }

    public Guid DoctorId { get; private set; }

    /// <summary>Start, as a real instant (UTC).</summary>
    public DateTimeOffset StartsAt { get; private set; }

    /// <summary>End (exclusive), as a real instant (UTC).</summary>
    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>The first and last local day, kept for display.</summary>
    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public bool AllDay { get; private set; }

    public string? Reason { get; private set; }

    public TimeOffStatus Status { get; private set; }

    public Guid RequestedBy { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? DecisionNote { get; private set; }

    public uint Version { get; private set; }

    /// <summary>Requested or approved time off still blocks the doctor's time.</summary>
    public bool IsLive => Status is TimeOffStatus.Requested or TimeOffStatus.Approved;

    public static TimeOff Request(Guid doctorId, DateTimeOffset startsAt, DateTimeOffset endsAt, DateOnly startDate, DateOnly endDate,
        bool allDay, string? reason, Guid requestedBy, DateTimeOffset now) =>
        new(doctorId, startsAt, endsAt, startDate, endDate, allDay, reason, requestedBy, now);

    public void Approve(Guid by, string? note, DateTimeOffset now) => Decide(TimeOffStatus.Approved, by, note, now);

    public void Decline(Guid by, string? note, DateTimeOffset now) => Decide(TimeOffStatus.Declined, by, note, now);

    /// <summary>The doctor withdraws a request, or anyone allowed cancels approved time off that has not ended.</summary>
    public void Cancel(Guid by, DateTimeOffset now)
    {
        if (!IsLive)
        {
            throw new BusinessRuleException("time_off_closed", "This time off is no longer open.");
        }

        if (EndsAt <= now)
        {
            throw new BusinessRuleException("time_off_past", "This time off is already over.");
        }

        Status = TimeOffStatus.Cancelled;
        DecidedBy = by;
        DecidedAt = now;
    }

    public bool Overlaps(DateTimeOffset start, DateTimeOffset end) => StartsAt < end && start < EndsAt;

    private void Decide(TimeOffStatus status, Guid by, string? note, DateTimeOffset now)
    {
        if (Status != TimeOffStatus.Requested)
        {
            throw new BusinessRuleException("time_off_already_decided", "This request has already been decided.");
        }

        var text = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (text is { Length: > 300 })
        {
            throw new ValidationException("note", "Use at most 300 characters.");
        }

        Status = status;
        DecidedBy = by;
        DecidedAt = now;
        DecisionNote = text;
    }
}
