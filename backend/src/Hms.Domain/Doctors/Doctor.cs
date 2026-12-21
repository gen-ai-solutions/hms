using Hms.Domain.Common;
using Hms.Domain.Scheduling;

namespace Hms.Domain.Doctors;

/// <summary>
/// A doctor's working profile at one hospital: department, specialty, registration,
/// fee, appointment length and weekly schedule. The login is a separate account with
/// the Doctor role; one account has at most one profile.
/// </summary>
public sealed class Doctor : Entity, IHospitalOwned, IAuditable
{
    public const int DefaultSlotMinutes = 15;
    public const int MinSlotMinutes = 5;
    public const int MaxSlotMinutes = 120;

    private List<TimeRange> _schedule = [];

    private Doctor() { }

    public Doctor(Guid userId, Guid departmentId)
    {
        UserId = userId;
        DepartmentId = departmentId;
        IsAcceptingBookings = true;
    }

    public Guid HospitalId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid DepartmentId { get; private set; }

    /// <summary>For example "Cardiology" or "General practice".</summary>
    public string Specialty { get; private set; } = string.Empty;

    /// <summary>Qualifications as shown to patients, for example "MBBS, FCPS (Medicine)".</summary>
    public string? Qualifications { get; private set; }

    /// <summary>PMDC (Pakistan Medical and Dental Council) registration number, unique in the hospital.</summary>
    public string RegistrationNumber { get; private set; } = string.Empty;

    /// <summary>Consultation fee in whole rupees, paid at the desk.</summary>
    public decimal ConsultationFee { get; private set; }

    /// <summary>Length of one appointment. The plan's default is 15 minutes.</summary>
    public int SlotMinutes { get; private set; } = DefaultSlotMinutes;

    /// <summary>When false, the doctor is hidden from booking but keeps their schedule.</summary>
    public bool IsAcceptingBookings { get; private set; }

    public string? Bio { get; private set; }

    /// <summary>The weekly clinic sessions, in the hospital's local time.</summary>
    public IReadOnlyList<TimeRange> Schedule => _schedule;

    public uint Version { get; private set; }

    public void UpdateProfile(Guid departmentId, string? specialty, string? qualifications, string? registrationNumber,
        decimal fee, int slotMinutes, bool acceptingBookings, string? bio)
    {
        var spec = specialty?.Trim() ?? string.Empty;
        if (spec.Length is < 2 or > 100)
        {
            throw new ValidationException("specialty", "Enter the specialty, for example General practice.");
        }

        var registration = (registrationNumber ?? string.Empty).Trim().ToUpperInvariant();
        if (registration.Length is < 3 or > 30 || !registration.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '/'))
        {
            throw new ValidationException("registrationNumber", "Enter the PMDC registration number, for example 12345-P.");
        }

        if (fee < 0 || fee > 1_000_000 || fee != decimal.Truncate(fee))
        {
            throw new ValidationException("consultationFee", "Enter the fee in whole rupees.");
        }

        if (slotMinutes is < MinSlotMinutes or > MaxSlotMinutes || slotMinutes % 5 != 0)
        {
            throw new ValidationException("slotMinutes", $"Use a multiple of 5 minutes between {MinSlotMinutes} and {MaxSlotMinutes}.");
        }

        if (slotMinutes != SlotMinutes && _schedule.Any(s => s.Length.TotalMinutes < slotMinutes))
        {
            throw new ValidationException("slotMinutes", "A weekly session is shorter than one appointment of this length.");
        }

        DepartmentId = departmentId;
        Specialty = spec;
        Qualifications = Optional(qualifications, 200, "qualifications");
        RegistrationNumber = registration;
        ConsultationFee = fee;
        SlotMinutes = slotMinutes;
        IsAcceptingBookings = acceptingBookings;
        Bio = Optional(bio, 1000, "bio");
    }

    /// <summary>
    /// Replaces the weekly schedule. Sessions may not overlap, must fit at least one
    /// appointment, and must lie inside the department's (or else the hospital's) opening hours.
    /// </summary>
    public void SetSchedule(IEnumerable<TimeRange> sessions, IReadOnlyList<TimeRange>? openingHours)
    {
        var list = WeeklyHours.Validate(sessions, "sessions");
        for (var i = 0; i < list.Count; i++)
        {
            var s = list[i];
            if (s.Length.TotalMinutes < SlotMinutes)
            {
                throw new ValidationException($"sessions[{i}]", $"A session must fit at least one {SlotMinutes}-minute appointment.");
            }

            if (!WeeklyHours.Allows(openingHours, s.Day, s.Start, s.End))
            {
                throw new ValidationException($"sessions[{i}]", $"{s.Day} {s.Start:HH\\:mm} to {s.End:HH\\:mm} is outside the opening hours.");
            }
        }

        _schedule = [.. list];
    }

    private static string? Optional(string? value, int max, string field)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return trimmed is { Length: var n } && n > max
            ? throw new ValidationException(field, $"Use at most {max} characters.")
            : trimmed;
    }
}
