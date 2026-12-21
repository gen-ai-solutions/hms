using Hms.Domain.Common;
using Hms.Domain.Scheduling;

namespace Hms.Domain.Hospitals;

/// <summary>
/// The rules a hospital's management sets for itself. One row per hospital, created with
/// the defaults the first time it is read.
/// </summary>
public sealed class HospitalSettings : IHospitalOwned, IAuditable
{
    public const int DefaultCancellationCutoffMinutes = 120;
    public const int DefaultBookingWindowDays = 30;
    public const int DefaultMinimumNoticeMinutes = 60;

    private List<TimeRange> _openingHours = [];

    private HospitalSettings() { }

    public HospitalSettings(Guid hospitalId)
    {
        HospitalId = hospitalId;
        Id = hospitalId;
    }

    /// <summary>Same as the hospital id (one settings row per hospital).</summary>
    public Guid Id { get; private set; }

    public Guid HospitalId { get; private set; }

    /// <summary>Opening hours; empty means no hospital-wide limit (departments may still set their own).</summary>
    public IReadOnlyList<TimeRange> OpeningHours => _openingHours;

    /// <summary>Patients may cancel or move an appointment until this many minutes before it (plan default 2 hours).</summary>
    public int CancellationCutoffMinutes { get; private set; } = DefaultCancellationCutoffMinutes;

    /// <summary>How many days ahead patients may book.</summary>
    public int BookingWindowDays { get; private set; } = DefaultBookingWindowDays;

    /// <summary>Patients cannot book a slot starting sooner than this (the desk can).</summary>
    public int MinimumNoticeMinutes { get; private set; } = DefaultMinimumNoticeMinutes;

    /// <summary>Whether patients get reminders 24 hours and 2 hours before (confirmations and cancellations are always sent).</summary>
    public bool SendReminders { get; private set; } = true;

    public uint Version { get; private set; }

    public void Update(IEnumerable<TimeRange>? openingHours, int cancellationCutoffMinutes, int bookingWindowDays, int minimumNoticeMinutes,
        bool sendReminders = true)
    {
        if (cancellationCutoffMinutes is < 0 or > 7 * 24 * 60)
        {
            throw new ValidationException("cancellationCutoffMinutes", "Use between 0 minutes and 7 days.");
        }

        if (bookingWindowDays is < 1 or > 365)
        {
            throw new ValidationException("bookingWindowDays", "Use between 1 and 365 days.");
        }

        if (minimumNoticeMinutes is < 0 or > 7 * 24 * 60)
        {
            throw new ValidationException("minimumNoticeMinutes", "Use between 0 minutes and 7 days.");
        }

        _openingHours = [.. WeeklyHours.Validate(openingHours, "openingHours")];
        CancellationCutoffMinutes = cancellationCutoffMinutes;
        BookingWindowDays = bookingWindowDays;
        MinimumNoticeMinutes = minimumNoticeMinutes;
        SendReminders = sendReminders;
    }

    /// <summary>The hospital's hours as a limit, or null when it set none.</summary>
    public IReadOnlyList<TimeRange>? HoursLimit => _openingHours.Count == 0 ? null : _openingHours;
}

/// <summary>A day the whole hospital's outpatient service is closed (Eid, a national holiday).</summary>
public sealed class Holiday : Entity, IHospitalOwned, IAuditable
{
    private Holiday() { }

    public Holiday(DateOnly date, string name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is < 2 or > 100)
        {
            throw new ValidationException("name", "Enter a name between 2 and 100 characters.");
        }

        Date = date;
        Name = trimmed;
    }

    public Guid HospitalId { get; private set; }

    public DateOnly Date { get; private set; }

    public string Name { get; private set; } = string.Empty;
}
