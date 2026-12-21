using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Application.Staff;
using Hms.Domain.Common;
using Hms.Domain.Hospitals;
using Hms.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Platform;

public sealed record CreateManagementAccountRequest(string FullName, string Phone, string? Email);

/// <summary>
/// Lets the platform owner give a new hospital its first management account. This is the
/// one place where the platform owner writes inside a hospital: the request switches to
/// that hospital's scope for this single account, and the account must change its
/// temporary password at first login. The platform owner still cannot read patient data.
/// </summary>
public interface IManagementAccountService
{
    Task<IReadOnlyList<StaffSummary>> ListAsync(Guid hospitalId, CancellationToken ct = default);

    Task<StaffWithTemporaryPassword> CreateAsync(Guid hospitalId, CreateManagementAccountRequest request, CancellationToken ct = default);
}

internal sealed class ManagementAccountService(
    IHmsDbContext db,
    ITenantContext tenant,
    UserManager<ApplicationUser> users,
    ITemporaryPasswordGenerator passwords,
    TimeProvider clock) : IManagementAccountService
{
    public async Task<IReadOnlyList<StaffSummary>> ListAsync(Guid hospitalId, CancellationToken ct = default)
    {
        await EnterHospitalAsync(hospitalId, ct);
        return await db.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Management)
            .OrderBy(u => u.FullName)
            .Select(u => new StaffSummary(u.Id, u.FullName, u.PhoneNumber!, u.Email, u.Role, u.IsActive,
                u.MustChangePassword, u.CreatedAt, u.LastLoginAt))
            .ToListAsync(ct);
    }

    public async Task<StaffWithTemporaryPassword> CreateAsync(Guid hospitalId, CreateManagementAccountRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var hospital = await EnterHospitalAsync(hospitalId, ct);
        if (hospital.Status != HospitalStatus.Active)
        {
            throw new BusinessRuleException("hospital_not_active", "Accounts can only be added to an active hospital.");
        }

        if (hospital.Limits.MaxStaff is { } limit
            && await db.Users.CountAsync(u => u.IsActive && u.Role != UserRole.Patient, ct) >= limit)
        {
            throw new BusinessRuleException("staff_limit_reached",
                $"This hospital's plan allows {limit} active staff accounts. Raise the plan first.");
        }

        var user = ApplicationUser.Create(hospitalId, UserRole.Management, PhoneNumber.ParseMobile(request.Phone),
            request.FullName, clock.GetUtcNow());
        user.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        user.MustChangePassword = true;
        var temporary = passwords.Generate();
        IdentityErrors.ThrowIfFailed(await users.CreateAsync(user, temporary));
        return new StaffWithTemporaryPassword(StaffService.ToSummary(user), temporary);
    }

    private async Task<Hospital> EnterHospitalAsync(Guid hospitalId, CancellationToken ct)
    {
        var hospital = await db.Hospitals.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hospitalId, ct)
            ?? throw new NotFoundException("Hospital");
        tenant.UseHospital(new HospitalSnapshot(hospital.Id, hospital.Slug, hospital.Name, hospital.Status, hospital.TimeZoneId));
        return hospital;
    }
}
