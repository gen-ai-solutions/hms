using Hms.Domain.Appointments;

namespace Hms.Application.Reports;

/// <summary>Counts for a set of appointments. Rates are 0 to 1, rounded to three places; null when there is nothing to divide by.</summary>
public sealed record AppointmentCounts(
    int Total,
    int Booked,
    int CheckedIn,
    int InConsultation,
    int Completed,
    int Cancelled,
    int NoShows,
    int WalkIns,
    int Online,
    int Desk,
    decimal? NoShowRate,
    decimal? CancellationRate);

public sealed record DayRow(DateOnly Date, AppointmentCounts Counts);

public sealed record DepartmentRow(Guid DepartmentId, string Department, AppointmentCounts Counts);

/// <summary>A doctor's work: counts, and the averages patients feel (minutes waited, minutes with the doctor).</summary>
public sealed record DoctorRow(Guid DoctorId, string Doctor, string Department, AppointmentCounts Counts, int? AverageWaitMinutes, int? AverageConsultationMinutes);

public sealed record MoneyByMethod(PaymentMethod Method, int Count, decimal Amount);

/// <summary>Fees settled in the period (by when they were paid or waived), and what is still owed for visits that happened.</summary>
public sealed record FeeSummary(decimal Collected, IReadOnlyList<MoneyByMethod> ByMethod, int WaivedCount, decimal WaivedAmount, int UnpaidCount, decimal UnpaidAmount);

/// <summary>
/// The management report for a period. Built from appointments only: counts, times and fees,
/// never anything from a visit record, so it carries no clinical information.
/// </summary>
public sealed record HospitalReport(
    DateOnly From,
    DateOnly To,
    Guid? DepartmentId,
    AppointmentCounts Totals,
    int UniquePatients,
    int NewPatients,
    int? AverageWaitMinutes,
    IReadOnlyList<DayRow> ByDay,
    IReadOnlyList<DepartmentRow> ByDepartment,
    IReadOnlyList<DoctorRow> ByDoctor,
    FeeSummary Fees);

/// <summary>Today at a glance for the desk and managers.</summary>
public sealed record TodayDoctor(Guid DoctorId, string Doctor, string Department, int Booked, int Waiting, int InConsultation, int Seen, int NoShows, int? AverageWaitMinutes, int? LongestWaitingMinutes);

public sealed record TodayReport(DateOnly Date, IReadOnlyList<TodayDoctor> Doctors, int Waiting, int Seen, int NoShows, int StillToArrive, IReadOnlyList<DayRow> WeekAhead);

/// <summary>One hospital on the platform owner's dashboard: usage against its plan. Counts only.</summary>
public sealed record PlatformHospitalRow(
    Guid HospitalId,
    string Name,
    string Slug,
    Domain.Hospitals.HospitalStatus Status,
    Domain.Hospitals.HospitalPlan Plan,
    int ActiveStaff,
    int? MaxStaff,
    int ActiveDoctors,
    int? MaxDoctors,
    int Patients,
    int AppointmentsThisMonth,
    int? MaxMonthlyAppointments,
    decimal? MonthlyUsage,
    DateTimeOffset? LastLoginAt);

public sealed record PlatformReport(
    int Hospitals,
    int ActiveHospitals,
    int Patients,
    int AppointmentsThisMonth,
    int AppointmentsLastMonth,
    IReadOnlyList<PlatformHospitalRow> ByHospital,
    IReadOnlyList<PlatformHospitalRow> NearLimits);
