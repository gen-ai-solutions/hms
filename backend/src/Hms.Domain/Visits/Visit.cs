using System.Text.RegularExpressions;
using Hms.Domain.Common;

namespace Hms.Domain.Visits;

public enum VisitStatus
{
    /// <summary>Being written; only its doctor sees it.</summary>
    Draft,

    /// <summary>Signed by the doctor and final. Patients see the summary; corrections are added as addenda.</summary>
    Final,
}

/// <summary>Measurements taken at the visit. Each is optional; values outside human ranges are refused as typing mistakes.</summary>
public sealed record Vitals(
    decimal? TemperatureC = null,
    int? PulsePerMinute = null,
    int? SystolicMmHg = null,
    int? DiastolicMmHg = null,
    int? RespiratoryRatePerMinute = null,
    int? OxygenSaturationPercent = null,
    decimal? WeightKg = null,
    decimal? HeightCm = null)
{
    public bool IsEmpty => this == new Vitals();

    /// <summary>Body mass index from weight and height, rounded to one decimal; null without both.</summary>
    public decimal? BodyMassIndex => WeightKg is { } w && HeightCm is { } h && h > 0 ? Math.Round(w / (h / 100m * (h / 100m)), 1) : null;

    public void Validate()
    {
        var errors = new Dictionary<string, string[]>();
        void Range<T>(string field, T? value, T min, T max, string unit) where T : struct, IComparable<T>
        {
            if (value is { } v && (v.CompareTo(min) < 0 || v.CompareTo(max) > 0))
            {
                errors[$"vitals.{char.ToLowerInvariant(field[0])}{field[1..]}"] = [$"Enter a value from {min} to {max} {unit}."];
            }
        }

        Range(nameof(TemperatureC), TemperatureC, 30m, 45m, "°C");
        Range(nameof(PulsePerMinute), PulsePerMinute, 20, 250, "per minute");
        Range(nameof(SystolicMmHg), SystolicMmHg, 50, 300, "mmHg");
        Range(nameof(DiastolicMmHg), DiastolicMmHg, 20, 200, "mmHg");
        Range(nameof(RespiratoryRatePerMinute), RespiratoryRatePerMinute, 4, 80, "per minute");
        Range(nameof(OxygenSaturationPercent), OxygenSaturationPercent, 50, 100, "%");
        Range(nameof(WeightKg), WeightKg, 0.3m, 400m, "kg");
        Range(nameof(HeightCm), HeightCm, 20m, 250m, "cm");
        if ((SystolicMmHg is null) != (DiastolicMmHg is null))
        {
            errors["vitals.diastolicMmHg"] = ["Enter both blood pressure numbers, or neither."];
        }
        else if (SystolicMmHg <= DiastolicMmHg)
        {
            errors["vitals.diastolicMmHg"] = ["The lower blood pressure number must be below the upper one."];
        }

        if (errors.Count > 0) throw new ValidationException(errors);
    }
}

/// <summary>A diagnosis in words, with an optional ICD-10 code such as J06.9.</summary>
public sealed partial record Diagnosis(string Description, string? Code = null)
{
    [GeneratedRegex(@"^[A-Z][0-9]{2}(\.[0-9A-Z]{1,4})?$")]
    private static partial Regex Icd10();

    public static Diagnosis Create(string? description, string? code, int index)
    {
        var text = description?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 200)
        {
            throw new ValidationException($"diagnoses[{index}].description", "Describe the diagnosis in up to 200 characters.");
        }

        var clean = string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();
        if (clean is not null && !Icd10().IsMatch(clean))
        {
            throw new ValidationException($"diagnoses[{index}].code", "Use an ICD-10 code such as J06.9, or leave it empty.");
        }

        return new Diagnosis(text, clean);
    }
}

/// <summary>One medicine on the prescription.</summary>
public sealed record PrescriptionLine(
    string Medicine,
    string Dose,
    string Frequency,
    int? DurationDays,
    string? Instructions,
    string? AllergyOverrideReason = null)
{
    public static PrescriptionLine Create(string? medicine, string? dose, string? frequency, int? durationDays,
        string? instructions, string? allergyOverrideReason, int index)
    {
        var errors = new Dictionary<string, string[]>();
        string Required(string field, string? value, int max, string message)
        {
            var text = value?.Trim() ?? string.Empty;
            if (text.Length == 0 || text.Length > max) errors[$"prescription[{index}].{field}"] = [message];
            return text;
        }

        var m = Required("medicine", medicine, 120, "Enter the medicine and strength, for example \"Amoxicillin 500 mg\".");
        var d = Required("dose", dose, 60, "Enter the dose, for example \"1 capsule\".");
        var f = Required("frequency", frequency, 60, "Enter how often, for example \"three times a day\".");
        if (durationDays is < 1 or > 365) errors[$"prescription[{index}].durationDays"] = ["Enter 1 to 365 days, or leave it empty for ongoing."];
        var i = instructions?.Trim();
        if (i is { Length: > 200 }) errors[$"prescription[{index}].instructions"] = ["Use at most 200 characters."];
        var o = string.IsNullOrWhiteSpace(allergyOverrideReason) ? null : allergyOverrideReason.Trim();
        if (o is { Length: > 200 }) errors[$"prescription[{index}].allergyOverrideReason"] = ["Use at most 200 characters."];
        if (errors.Count > 0) throw new ValidationException(errors);
        return new PrescriptionLine(m, d, f, durationDays, string.IsNullOrEmpty(i) ? null : i, o);
    }
}

/// <summary>A correction or note added to a signed visit. Signed visits are never edited in place.</summary>
public sealed record Addendum(DateTimeOffset At, Guid ById, string ByName, string Text);

/// <summary>
/// What happened at one appointment: vitals, the complaint, the doctor's notes, diagnoses,
/// the prescription, advice for the patient and any follow-up. One per appointment. The
/// doctor writes it as a draft and signs it; after that it changes only by addenda.
/// </summary>
public sealed class Visit : Entity, IHospitalOwned, IClinicalRecord
{
    public const int MaxDiagnoses = 10;
    public const int MaxPrescriptionLines = 20;

    private List<Diagnosis> _diagnoses = [];
    private List<PrescriptionLine> _prescription = [];
    private List<Addendum> _addenda = [];

    private Visit() { }

    public Guid HospitalId { get; private set; }

    public Guid AppointmentId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid DoctorId { get; private set; }

    public VisitStatus Status { get; private set; }

    public Vitals? Vitals { get; private set; }

    /// <summary>Why the patient came, in their words.</summary>
    public string? ChiefComplaint { get; private set; }

    /// <summary>History, examination and reasoning. Doctors only; not shown to patients.</summary>
    public string? ClinicalNotes { get; private set; }

    public IReadOnlyList<Diagnosis> Diagnoses => _diagnoses;

    public IReadOnlyList<PrescriptionLine> Prescription => _prescription;

    /// <summary>What the patient should do, shown on their visit summary.</summary>
    public string? AdviceToPatient { get; private set; }

    public DateOnly? FollowUpDate { get; private set; }

    public string? FollowUpNote { get; private set; }

    public IReadOnlyList<Addendum> Addenda => _addenda;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? SignedAt { get; private set; }

    public Guid? SignedBy { get; private set; }

    public uint Version { get; private set; }

    public static Visit Start(Guid appointmentId, Guid patientId, Guid doctorId, DateTimeOffset now) => new()
    {
        AppointmentId = appointmentId,
        PatientId = patientId,
        DoctorId = doctorId,
        Status = VisitStatus.Draft,
        CreatedAt = now,
        UpdatedAt = now,
    };

    public void Write(Vitals? vitals, string? chiefComplaint, string? clinicalNotes, IReadOnlyList<Diagnosis> diagnoses,
        IReadOnlyList<PrescriptionLine> prescription, string? adviceToPatient, DateOnly? followUpDate, string? followUpNote,
        DateOnly visitDay, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(diagnoses);
        ArgumentNullException.ThrowIfNull(prescription);
        if (Status == VisitStatus.Final)
        {
            throw new BusinessRuleException("visit_signed", "This visit is signed. Add an addendum to correct or add to it.");
        }

        vitals?.Validate();
        var errors = new Dictionary<string, string[]>();
        if (diagnoses.Count > MaxDiagnoses) errors["diagnoses"] = [$"Up to {MaxDiagnoses} diagnoses."];
        if (prescription.Count > MaxPrescriptionLines) errors["prescription"] = [$"Up to {MaxPrescriptionLines} medicines."];
        if (followUpDate is { } due && (due <= visitDay || due > visitDay.AddDays(365)))
        {
            errors["followUpDate"] = ["Choose a follow-up date after the visit and within a year."];
        }

        var complaint = Clean(chiefComplaint, 500, "chiefComplaint", errors);
        var notes = Clean(clinicalNotes, 10_000, "clinicalNotes", errors);
        var advice = Clean(adviceToPatient, 2_000, "adviceToPatient", errors);
        var followNote = Clean(followUpNote, 300, "followUpNote", errors);
        if (followNote is not null && followUpDate is null) errors["followUpDate"] = ["Choose the follow-up date."];
        if (errors.Count > 0) throw new ValidationException(errors);

        Vitals = vitals is null || vitals.IsEmpty ? null : vitals;
        ChiefComplaint = complaint;
        ClinicalNotes = notes;
        _diagnoses = [.. diagnoses];
        _prescription = [.. prescription];
        AdviceToPatient = advice;
        FollowUpDate = followUpDate;
        FollowUpNote = followNote;
        UpdatedAt = now;
    }

    /// <summary>Makes the visit final. It needs at least a complaint or a diagnosis, so an empty visit is never signed.</summary>
    public void Sign(Guid by, DateTimeOffset now)
    {
        if (Status == VisitStatus.Final)
        {
            throw new BusinessRuleException("visit_signed", "This visit is already signed.");
        }

        if (ChiefComplaint is null && _diagnoses.Count == 0)
        {
            throw new BusinessRuleException("visit_incomplete", "Add the complaint or at least one diagnosis before signing.");
        }

        Status = VisitStatus.Final;
        SignedAt = now;
        SignedBy = by;
        UpdatedAt = now;
    }

    public void AddAddendum(Guid by, string byName, string? text, DateTimeOffset now)
    {
        if (Status != VisitStatus.Final)
        {
            throw new BusinessRuleException("visit_not_signed", "Change the draft directly; addenda are for signed visits.");
        }

        var clean = text?.Trim();
        if (string.IsNullOrEmpty(clean) || clean.Length > 2_000)
        {
            throw new ValidationException("text", "Write the addendum in up to 2,000 characters.");
        }

        _addenda = [.. _addenda, new Addendum(now, by, byName, clean)];
        UpdatedAt = now;
    }

    private static string? Clean(string? value, int max, string field, Dictionary<string, string[]> errors)
    {
        var text = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (text is { Length: var n } && n > max) errors[field] = [$"Use at most {max:N0} characters."];
        return text;
    }
}
