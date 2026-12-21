using Hms.Domain.Doctors;
using Hms.Domain.Scheduling;

namespace Hms.Application.Setup;

/// <summary>A weekly period as the API carries it: day name and "HH:mm" times.</summary>
public sealed record TimeRangeDto(DayOfWeek Day, TimeOnly Start, TimeOnly End)
{
    public TimeRange ToDomain() => new(Day, Start, End);

    public static TimeRangeDto From(TimeRange r) => new(r.Day, r.Start, r.End);
}

public sealed record HospitalSettingsDto(
    IReadOnlyList<TimeRangeDto> OpeningHours, int CancellationCutoffMinutes, int BookingWindowDays, int MinimumNoticeMinutes,
    bool SendReminders = true);

public sealed record HolidayDto(Guid Id, DateOnly Date, string Name);

public sealed record CreateHolidayRequest(DateOnly Date, string Name);

public sealed record DepartmentAdminDto(
    Guid Id, string Name, string? Description, bool IsActive, IReadOnlyList<TimeRangeDto>? OpeningHours,
    IReadOnlyList<PersonRef> Managers, int DoctorCount);

public sealed record PersonRef(Guid Id, string FullName);

public sealed record SaveDepartmentRequest(string Name, string? Description, IReadOnlyList<TimeRangeDto>? OpeningHours);

public sealed record SetManagersRequest(IReadOnlyList<Guid> UserIds);

public sealed record NewDoctorAccount(string FullName, string Phone, string? Email);

/// <summary>Either <see cref="UserId"/> (an existing Doctor account) or <see cref="NewAccount"/>.</summary>
public sealed record CreateDoctorRequest(
    Guid? UserId, NewDoctorAccount? NewAccount, Guid DepartmentId, string Specialty, string? Qualifications,
    string RegistrationNumber, decimal ConsultationFee, int? SlotMinutes, string? Bio);

public sealed record UpdateDoctorRequest(
    Guid DepartmentId, string Specialty, string? Qualifications, string RegistrationNumber, decimal ConsultationFee,
    int SlotMinutes, bool IsAcceptingBookings, string? Bio);

public sealed record SetScheduleRequest(IReadOnlyList<TimeRangeDto> Sessions);

public sealed record DoctorAdminDto(
    Guid Id, Guid UserId, string FullName, string Phone, bool AccountActive, Guid DepartmentId, string DepartmentName,
    string Specialty, string? Qualifications, string RegistrationNumber, decimal ConsultationFee, int SlotMinutes,
    bool IsAcceptingBookings, string? Bio, IReadOnlyList<TimeRangeDto> Schedule);

public sealed record CreatedDoctorDto(DoctorAdminDto Doctor, string? TemporaryPassword);

public sealed record PublicDoctorDto(
    Guid Id, string FullName, Guid DepartmentId, string DepartmentName, string Specialty, string? Qualifications,
    decimal ConsultationFee, int SlotMinutes, string? Bio, IReadOnlyList<TimeRangeDto> Schedule);

public sealed record TimeOffDto(
    Guid Id, Guid DoctorId, string DoctorName, DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateOnly StartDate,
    DateOnly EndDate, bool AllDay, string? Reason, TimeOffStatus Status, DateTimeOffset RequestedAt,
    string? DecidedByName, DateTimeOffset? DecidedAt, string? DecisionNote);

/// <summary>Whole days when <see cref="StartTime"/> and <see cref="EndTime"/> are empty; otherwise
/// from the start time on the first day to the end time on the last day.</summary>
public sealed record TimeOffRequest(DateOnly StartDate, DateOnly EndDate, TimeOnly? StartTime, TimeOnly? EndTime, string? Reason);

public sealed record DecisionRequest(string? Note);
