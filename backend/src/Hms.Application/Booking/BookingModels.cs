using Hms.Domain.Appointments;
using Hms.Domain.Patients;

namespace Hms.Application.Booking;

public sealed record SlotDto(DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateOnly LocalDate, string LocalTime);

public sealed record DaySlotsDto(DateOnly Date, IReadOnlyList<SlotDto> Slots);

public sealed record DoctorSlotsDto(Guid DoctorId, string DoctorName, int SlotMinutes, decimal Fee, IReadOnlyList<DaySlotsDto> Days);

public sealed record PatientRef(Guid Id, string FullName, string MedicalRecordNumber, string Phone);

public sealed record DoctorRef(Guid Id, string FullName, string DepartmentName);

public sealed record AppointmentDto(
    Guid Id, PatientRef Patient, DoctorRef Doctor, DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateOnly LocalDate,
    string LocalTime, AppointmentStatus Status, AppointmentSource Source, string? Reason, decimal Fee, FeeStatus FeeStatus,
    bool PatientCanChange, string? CancellationReason, int RescheduleCount,
    int? TokenNumber = null, DateTimeOffset? CheckedInAt = null, DateTimeOffset? ConsultationStartedAt = null,
    DateTimeOffset? CompletedAt = null, PaymentMethod? PaymentMethod = null, string? ReceiptNumber = null, string? FeeNote = null,
    int? PeopleAhead = null);

public sealed record BookRequest(Guid PatientId, Guid DoctorId, DateTimeOffset StartsAt, string? Reason);

public sealed record RescheduleRequest(DateTimeOffset StartsAt);

public sealed record CancelRequest(string? Reason);

public sealed record RegisterDeskPatientRequest(
    string FullName, string Phone, DateOnly? DateOfBirth, Sex? Sex, string? Email);

/// <summary>An appointment the desk should look at: the doctor is away, the hospital is closed,
/// or the doctor no longer takes bookings.</summary>
public sealed record AttentionItem(AppointmentDto Appointment, string Problem);

public sealed record PatientPasswordReset(string TemporaryPassword);
