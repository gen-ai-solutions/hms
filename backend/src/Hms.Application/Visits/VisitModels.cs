using Hms.Application.Booking;
using Hms.Application.Patients;
using Hms.Domain.Visits;

namespace Hms.Application.Visits;

public sealed record DiagnosisInput(string? Description, string? Code);

public sealed record PrescriptionInput(string? Medicine, string? Dose, string? Frequency, int? DurationDays, string? Instructions, string? AllergyOverrideReason);

/// <summary>The whole draft, saved at once.</summary>
public sealed record SaveVisitRequest(
    Vitals? Vitals,
    string? ChiefComplaint,
    string? ClinicalNotes,
    IReadOnlyList<DiagnosisInput>? Diagnoses,
    IReadOnlyList<PrescriptionInput>? Prescription,
    string? AdviceToPatient,
    DateOnly? FollowUpDate,
    string? FollowUpNote);

public sealed record AddendumRequest(string? Text);

/// <summary>A visit as doctors see it, with the clinical notes.</summary>
public sealed record VisitDto(
    Guid Id,
    Guid AppointmentId,
    DateOnly Date,
    string DoctorName,
    string DepartmentName,
    VisitStatus Status,
    Vitals? Vitals,
    decimal? BodyMassIndex,
    string? ChiefComplaint,
    string? ClinicalNotes,
    IReadOnlyList<Diagnosis> Diagnoses,
    IReadOnlyList<PrescriptionLine> Prescription,
    string? AdviceToPatient,
    DateOnly? FollowUpDate,
    string? FollowUpNote,
    IReadOnlyList<Addendum> Addenda,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? SignedAt);

/// <summary>What the doctor's visit screen needs: the appointment, the patient (with allergies) and the visit so far.</summary>
public sealed record VisitWorkspaceDto(AppointmentDto Appointment, PatientProfile Patient, VisitDto? Visit, bool CanWrite);

/// <summary>A patient's history at this hospital, for a doctor treating them.</summary>
public sealed record PatientHistoryDto(PatientProfile Patient, IReadOnlyList<VisitDto> Visits);

/// <summary>A visit as the patient sees it: no clinical notes.</summary>
public sealed record PatientVisitDto(
    Guid Id,
    DateOnly Date,
    string PatientName,
    string DoctorName,
    string DepartmentName,
    Vitals? Vitals,
    string? ChiefComplaint,
    IReadOnlyList<Diagnosis> Diagnoses,
    IReadOnlyList<PrescriptionLine> Prescription,
    string? AdviceToPatient,
    DateOnly? FollowUpDate,
    string? FollowUpNote,
    IReadOnlyList<string> Addenda,
    DateTimeOffset? SignedAt);

/// <summary>A follow-up for the desk: who, with whom, by when, and whether it is booked. No clinical content.</summary>
public sealed record FollowUpDto(
    Guid VisitId,
    PatientRef Patient,
    DoctorRef Doctor,
    DateOnly DueDate,
    DateOnly VisitDate,
    Guid? BookedAppointmentId,
    DateOnly? BookedFor);

/// <summary>Visits a doctor still has to sign, and finished appointments with no visit written.</summary>
public sealed record UnsignedItem(Guid AppointmentId, DateOnly Date, string LocalTime, string PatientName, bool HasDraft);
