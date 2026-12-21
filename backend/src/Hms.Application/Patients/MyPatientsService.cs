using Hms.Application.Abstractions;
using Hms.Domain.Audit;
using Hms.Domain.Common;
using Hms.Domain.Patients;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Patients;

/// <summary>A signed-in patient's own record and the family members they look after.</summary>
public interface IMyPatientsService
{
    Task<IReadOnlyList<PatientProfile>> ListAsync(CancellationToken ct = default);

    Task<PatientProfile> GetAsync(Guid patientId, CancellationToken ct = default);

    Task<PatientProfile> AddFamilyMemberAsync(AddFamilyMemberRequest request, CancellationToken ct = default);

    Task<PatientProfile> UpdateAsync(Guid patientId, UpdatePatientRequest request, CancellationToken ct = default);
}

internal sealed class MyPatientsService(
    IHmsDbContext db,
    ICurrentUser currentUser,
    IHospitalCounters counters,
    PatientProfileUpdater updater,
    IAuditLog audit,
    TimeProvider clock) : IMyPatientsService
{
    /// <summary>One account may look after itself and up to 9 family members.</summary>
    public const int MaxPatientsPerAccount = 10;

    public async Task<IReadOnlyList<PatientProfile>> ListAsync(CancellationToken ct = default)
    {
        var userId = currentUser.RequiredUserId;
        var patients = await db.Patients.AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.IsAccountHolder).ThenBy(p => p.FullName)
            .ToListAsync(ct);
        var today = Today();
        return [.. patients.Select(p => p.ToProfile(today))];
    }

    public async Task<PatientProfile> GetAsync(Guid patientId, CancellationToken ct = default)
    {
        var patient = await FindOwnAsync(patientId, ct);
        await audit.RecordAsync(AuditAction.View, nameof(Patient), patient.Id.ToString(), ct: ct);
        return patient.ToProfile(Today());
    }

    public async Task<PatientProfile> AddFamilyMemberAsync(AddFamilyMemberRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var userId = currentUser.RequiredUserId;
        var holder = await db.Patients.FirstOrDefaultAsync(p => p.UserId == userId && p.IsAccountHolder, ct)
            ?? throw new NotFoundException("Your patient record");
        if (await db.Patients.CountAsync(p => p.UserId == userId, ct) >= MaxPatientsPerAccount)
        {
            throw new BusinessRuleException("family_limit_reached",
                $"One account can look after at most {MaxPatientsPerAccount} people. Ask at the front desk if you need more.");
        }

        // Children often have no phone of their own: the account holder's number is used.
        var phone = string.IsNullOrWhiteSpace(request.Phone) ? PhoneNumber.Parse(holder.Phone) : PhoneNumber.Parse(request.Phone);
        var mrn = await Accounts.MedicalRecordNumbers.NextAsync(counters, ct);
        var member = Patient.Create(mrn, userId, isAccountHolder: false, request.FullName, phone,
            request.DateOfBirth, request.Sex, clock.GetUtcNow());
        db.Patients.Add(member);
        await db.SaveChangesAsync(ct);
        return member.ToProfile(Today());
    }

    public async Task<PatientProfile> UpdateAsync(Guid patientId, UpdatePatientRequest request, CancellationToken ct = default)
    {
        var patient = await FindOwnAsync(patientId, ct);
        updater.Apply(patient, request);
        await db.SaveChangesAsync(ct);
        return patient.ToProfile(Today());
    }

    /// <summary>Only records this account looks after; anything else is "not found", never "forbidden",
    /// so ids of other people's records reveal nothing.</summary>
    private async Task<Patient> FindOwnAsync(Guid patientId, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId;
        return await db.Patients.FirstOrDefaultAsync(p => p.Id == patientId && p.UserId == userId, ct)
            ?? throw new NotFoundException("Patient");
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}
