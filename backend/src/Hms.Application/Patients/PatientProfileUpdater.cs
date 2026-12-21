using Hms.Application.Abstractions;
using Hms.Domain.Common;
using Hms.Domain.Patients;

namespace Hms.Application.Patients;

/// <summary>Applies an <see cref="UpdatePatientRequest"/> to a patient. Shared by the patient's own
/// screens and (from Stage 4) the front desk.</summary>
public sealed class PatientProfileUpdater(INationalIdProtector nationalIds, TimeProvider clock)
{
    public void Apply(Patient patient, UpdatePatientRequest request)
    {
        ArgumentNullException.ThrowIfNull(patient);
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.GetUtcNow();

        patient.UpdateDetails(request.FullName, PhoneNumber.Parse(request.Phone), request.Email, request.DateOfBirth,
            request.Sex, request.BloodGroup, now);

        var allergies = (request.Allergies ?? [])
            .Select((a, i) => PatientAllergy.Create(a.Code, a.Severity, a.Description, i))
            .ToList();
        patient.SetAllergies(allergies, request.NoKnownAllergies, now);

        patient.SetEmergencyContact(
            request.EmergencyContact is { } c ? EmergencyContact.Create(c.Name, c.Relationship, c.Phone) : null, now);

        if (request.NationalId is not null)
        {
            if (request.NationalId.Trim().Length == 0)
            {
                patient.SetNationalId(null, null, now);
            }
            else
            {
                var digits = NationalId.NormalizeCnic(request.NationalId);
                patient.SetNationalId(nationalIds.Protect(digits), digits[^4..], now);
            }
        }

        patient.SetReminderPreference(request.ReceiveReminders, now);
    }
}
