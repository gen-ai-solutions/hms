using Hms.Domain.Patients;

namespace Hms.Application.Patients;

public sealed record AllergyDto(string Code, string Name, AllergySeverity Severity, string? Description);

public sealed record EmergencyContactDto(string Name, string Relationship, string Phone);

/// <summary>A patient's profile as the patient (or the account holder) sees it.</summary>
public sealed record PatientProfile(
    Guid Id,
    string MedicalRecordNumber,
    bool IsAccountHolder,
    string FullName,
    string Phone,
    string? Email,
    DateOnly DateOfBirth,
    int Age,
    Sex Sex,
    BloodGroup? BloodGroup,
    IReadOnlyList<AllergyDto> Allergies,
    bool NoKnownAllergies,
    EmergencyContactDto? EmergencyContact,
    string? NationalIdMasked,
    bool ReceiveReminders,
    bool HasLogin = false);

public sealed record AllergyInput(string Code, AllergySeverity Severity = AllergySeverity.Unknown, string? Description = null);

/// <summary>
/// Full profile update. <see cref="NationalId"/>: null leaves it unchanged, an empty string
/// removes it, anything else replaces it.
/// </summary>
public sealed record UpdatePatientRequest(
    string FullName,
    string Phone,
    string? Email,
    DateOnly DateOfBirth,
    Sex Sex,
    BloodGroup? BloodGroup,
    IReadOnlyList<AllergyInput>? Allergies,
    bool NoKnownAllergies,
    EmergencyContactDto? EmergencyContact,
    string? NationalId,
    bool ReceiveReminders = true);

public sealed record AddFamilyMemberRequest(string FullName, DateOnly DateOfBirth, Sex Sex, string? Phone);

internal static class PatientMapping
{
    public static PatientProfile ToProfile(this Patient p, DateOnly today) => new(
        p.Id, p.MedicalRecordNumber, p.IsAccountHolder, p.FullName, p.Phone, p.Email, p.DateOfBirth, p.AgeOn(today),
        p.Sex, p.BloodGroup,
        [.. p.Allergies.Select(a => new AllergyDto(a.Code, AllergenCatalog.Find(a.Code)?.Name ?? a.Code, a.Severity, a.Description))],
        p.NoKnownAllergies,
        p.EmergencyContact is { } c ? new EmergencyContactDto(c.Name, c.Relationship, c.Phone) : null,
        p.NationalIdLast4 is { Length: 4 } last4 ? $"*****-****{last4[..3]}-{last4[3..]}" : null,
        p.ReceiveReminders,
        p.UserId is not null);
}
