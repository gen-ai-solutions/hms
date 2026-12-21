using Hms.Domain.Common;

namespace Hms.Domain.Patients;

/// <summary>
/// A patient's record at one hospital. Separate from the login: one account can look
/// after several patients (the account holder and family members, for example a
/// parent booking for children), and the front desk can register a patient who has
/// no account at all.
/// </summary>
public sealed class Patient : Entity, IHospitalOwned, IAuditable
{
    private List<PatientAllergy> _allergies = [];

    private Patient() { }

    public Guid HospitalId { get; private set; }

    /// <summary>The account that manages this record, if any.</summary>
    public Guid? UserId { get; private set; }

    /// <summary>True when this record is the account holder themselves (not a family member).</summary>
    public bool IsAccountHolder { get; private set; }

    /// <summary>The hospital's own number for the patient (MRN-000123), unique in the hospital.</summary>
    public string MedicalRecordNumber { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    /// <summary>Contact number in E.164. Not unique: families often share one phone.</summary>
    public string Phone { get; private set; } = string.Empty;

    public string? Email { get; private set; }

    public DateOnly DateOfBirth { get; private set; }

    public Sex Sex { get; private set; }

    public BloodGroup? BloodGroup { get; private set; }

    public IReadOnlyList<PatientAllergy> Allergies => _allergies;

    /// <summary>
    /// True when someone confirmed the patient has no known allergies. Distinguishes
    /// "checked: none" from "never asked", which matters to a prescribing doctor.
    /// </summary>
    public bool NoKnownAllergies { get; private set; }

    public EmergencyContact? EmergencyContact { get; private set; }

    /// <summary>National identity number (CNIC), encrypted by the application. Optional.</summary>
    public string? NationalIdEncrypted { get; private set; }

    /// <summary>Last four digits of the national id, for recognising it on screen without decrypting.</summary>
    public string? NationalIdLast4 { get; private set; }

    /// <summary>Whether to send appointment reminders (Stage 7).</summary>
    public bool ReceiveReminders { get; private set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Patient Create(
        string medicalRecordNumber,
        Guid? userId,
        bool isAccountHolder,
        string fullName,
        PhoneNumber phone,
        DateOnly dateOfBirth,
        Sex sex,
        DateTimeOffset now)
    {
        var patient = new Patient
        {
            MedicalRecordNumber = medicalRecordNumber,
            UserId = userId,
            IsAccountHolder = isAccountHolder && userId is not null,
            CreatedAt = now,
        };
        patient.UpdateDetails(fullName, phone, null, dateOfBirth, sex, null, now);
        return patient;
    }

    public void UpdateDetails(string fullName, PhoneNumber phone, string? email, DateOnly dateOfBirth, Sex sex,
        BloodGroup? bloodGroup, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(phone);
        var name = fullName?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 120)
        {
            throw new ValidationException("fullName", "Enter a name between 2 and 120 characters.");
        }

        var today = DateOnly.FromDateTime(now.UtcDateTime);
        // Allow a day of slack for time zones ahead of UTC (a baby born "today" in Karachi).
        if (dateOfBirth > today.AddDays(1) || dateOfBirth < new DateOnly(1900, 1, 1))
        {
            throw new ValidationException("dateOfBirth", "Enter a real date of birth.");
        }

        FullName = name;
        Phone = phone.Value;
        Email = ValidEmail(email);
        DateOfBirth = dateOfBirth;
        Sex = sex;
        BloodGroup = bloodGroup;
        UpdatedAt = now;
    }

    public void SetAllergies(IReadOnlyCollection<PatientAllergy> allergies, bool noKnownAllergies, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(allergies);
        if (noKnownAllergies && allergies.Count > 0)
        {
            throw new ValidationException("noKnownAllergies", "Either list allergies or confirm there are none, not both.");
        }

        var duplicates = allergies.Where(a => a.Code != AllergenCatalog.OtherCode).GroupBy(a => a.Code).Where(g => g.Count() > 1).ToList();
        if (duplicates.Count > 0)
        {
            throw new ValidationException("allergies", $"'{AllergenCatalog.Find(duplicates[0].Key)!.Name}' is listed twice.");
        }

        if (allergies.Count > 30)
        {
            throw new ValidationException("allergies", "Record at most 30 allergies.");
        }

        _allergies = [.. allergies];
        NoKnownAllergies = noKnownAllergies;
        UpdatedAt = now;
    }

    public void SetEmergencyContact(EmergencyContact? contact, DateTimeOffset now)
    {
        EmergencyContact = contact;
        UpdatedAt = now;
    }

    public void SetNationalId(string? encrypted, string? last4, DateTimeOffset now)
    {
        NationalIdEncrypted = encrypted;
        NationalIdLast4 = last4;
        UpdatedAt = now;
    }

    public void SetReminderPreference(bool receive, DateTimeOffset now)
    {
        ReceiveReminders = receive;
        UpdatedAt = now;
    }

    /// <summary>Attaches a desk-registered record to an account (done in person at the desk).</summary>
    public void LinkToAccount(Guid userId, bool isAccountHolder, DateTimeOffset now)
    {
        if (UserId is not null && UserId != userId)
        {
            throw new ConflictException("patient_already_linked", "This patient record is already linked to another account.");
        }

        UserId = userId;
        IsAccountHolder = isAccountHolder;
        UpdatedAt = now;
    }

    /// <summary>Age in whole years on a given date.</summary>
    public int AgeOn(DateOnly date)
    {
        var age = date.Year - DateOfBirth.Year;
        if (date < DateOfBirth.AddYears(age))
        {
            age--;
        }

        return Math.Max(0, age);
    }

    private static string? ValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var trimmed = email.Trim();
        var at = trimmed.IndexOf('@', StringComparison.Ordinal);
        return trimmed.Length <= 254 && at > 0 && trimmed.IndexOf('.', at) > at + 1 && !trimmed.EndsWith('.')
            ? trimmed
            : throw new ValidationException("email", "Enter a valid email address.");
    }
}
