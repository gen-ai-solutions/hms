using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Domain.Common;
using Hms.Domain.Identity;
using Hms.Domain.Patients;
using Microsoft.AspNetCore.Identity;

namespace Hms.Application.Accounts;

public interface IPatientRegistrationService
{
    /// <summary>Creates the patient's login and own record; returns the new user.</summary>
    Task<ApplicationUser> RegisterAsync(RegisterPatientRequest request, CancellationToken ct = default);
}

internal sealed class PatientRegistrationService(
    IHmsDbContext db,
    UserManager<ApplicationUser> users,
    ITenantContext tenant,
    IHospitalCounters counters,
    TimeProvider clock) : IPatientRegistrationService
{
    public async Task<ApplicationUser> RegisterAsync(RegisterPatientRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new Dictionary<string, string[]>();
        if (request.DateOfBirth is null) errors["dateOfBirth"] = ["Enter your date of birth."];
        if (request.Sex is null) errors["sex"] = ["Choose an option."];
        if (errors.Count > 0) throw new ValidationException(errors);

        var phone = PhoneNumber.ParseMobile(request.Phone);
        var now = clock.GetUtcNow();
        var hospitalId = tenant.RequiredHospitalId;

        // Account and patient record are created together or not at all.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var user = ApplicationUser.Create(hospitalId, UserRole.Patient, phone, request.FullName, now);
        user.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        IdentityErrors.ThrowIfFailed(await users.CreateAsync(user, request.Password ?? string.Empty));

        var mrn = await MedicalRecordNumbers.NextAsync(counters, ct);
        var patient = Patient.Create(mrn, user.Id, isAccountHolder: true, request.FullName, phone,
            request.DateOfBirth!.Value, request.Sex!.Value, now);
        patient.UpdateDetails(request.FullName, phone, user.Email, request.DateOfBirth!.Value, request.Sex!.Value, null, now);
        db.Patients.Add(patient);
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
        return user;
    }
}

/// <summary>Medical record numbers: MRN-000001, MRN-000002, ... per hospital.</summary>
public static class MedicalRecordNumbers
{
    public const string Counter = "medical_record_number";

    public static async Task<string> NextAsync(IHospitalCounters counters, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(counters);
        var next = await counters.NextAsync(Counter, ct);
        return $"MRN-{next.ToString("D6", System.Globalization.CultureInfo.InvariantCulture)}";
    }
}
