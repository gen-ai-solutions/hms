using Hms.Application.Booking;
using Hms.Domain.Appointments;

namespace Hms.Application.Clinic;

/// <summary>Check-in at the desk. <see cref="PayWith"/> records the fee as paid at the same time.</summary>
public sealed record CheckInRequest(PaymentMethod? PayWith = null);

public sealed record WalkInRequest(Guid PatientId, Guid DoctorId, string? Reason, PaymentMethod? PayWith = null);

public sealed record PaymentRequest(PaymentMethod Method);

public sealed record WaiveFeeRequest(string? Note);

public sealed record NoShowSweepResult(int Marked);

/// <summary>
/// One doctor's day: who is with the doctor, who is waiting (in token order), who has not
/// arrived yet, and what is finished.
/// </summary>
public sealed record DoctorDayDto(
    DoctorRef Doctor,
    DateOnly Date,
    AppointmentDto? NowSeeing,
    IReadOnlyList<AppointmentDto> Waiting,
    IReadOnlyList<AppointmentDto> NotArrived,
    IReadOnlyList<AppointmentDto> Finished,
    int AverageWaitMinutes);

/// <summary>What the waiting-room screen shows for one doctor: token numbers only, never names.</summary>
public sealed record QueueBoardEntry(Guid DoctorId, string DoctorName, string DepartmentName, int? NowSeeing, IReadOnlyList<int> Next, int Waiting);
