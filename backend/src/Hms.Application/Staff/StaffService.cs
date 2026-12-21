using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Domain.Audit;
using Hms.Domain.Common;
using Hms.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Staff;

/// <summary>Management's control of staff accounts (management, managers, doctors).</summary>
public interface IStaffService
{
    Task<PagedResult<StaffSummary>> ListAsync(UserRole? role, bool? active, string? search, int? page, int? pageSize, CancellationToken ct = default);

    Task<StaffSummary> GetAsync(Guid id, CancellationToken ct = default);

    Task<StaffWithTemporaryPassword> CreateAsync(CreateStaffRequest request, CancellationToken ct = default);

    Task<StaffSummary> UpdateAsync(Guid id, UpdateStaffRequest request, CancellationToken ct = default);

    Task<StaffSummary> DisableAsync(Guid id, CancellationToken ct = default);

    Task<StaffSummary> EnableAsync(Guid id, CancellationToken ct = default);

    Task<StaffWithTemporaryPassword> ResetPasswordAsync(Guid id, CancellationToken ct = default);

    /// <summary>Turns off a colleague's two-step login, for when they lose the phone with the app.</summary>
    Task<StaffSummary> ResetTwoStepAsync(Guid id, CancellationToken ct = default);
}

internal sealed class StaffService(
    IHmsDbContext db,
    UserManager<ApplicationUser> users,
    ITenantContext tenant,
    ICurrentUser currentUser,
    ITemporaryPasswordGenerator passwords,
    ISessionRevoker sessions,
    IAuditLog audit,
    TimeProvider clock) : IStaffService
{
    private static readonly UserRole[] StaffRoles = [UserRole.Management, UserRole.Manager, UserRole.Doctor];

    public async Task<PagedResult<StaffSummary>> ListAsync(
        UserRole? role, bool? active, string? search, int? page, int? pageSize, CancellationToken ct = default)
    {
        var (p, size) = Paging.Normalize(page, pageSize);
        var query = db.Users.AsNoTracking().Where(u => StaffRoles.Contains(u.Role));
        if (role is not null) query = query.Where(u => u.Role == role);
        if (active is not null) query = query.Where(u => u.IsActive == active);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            var digits = new string(term.Where(char.IsDigit).ToArray());
            query = query.Where(u => u.FullName.ToLower().Contains(term)
                || (digits.Length >= 4 && u.PhoneNumber!.Contains(digits)));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.FullName).Skip((p - 1) * size).Take(size)
            .Select(u => new StaffSummary(u.Id, u.FullName, u.PhoneNumber!, u.Email, u.Role, u.IsActive,
                u.MustChangePassword, u.CreatedAt, u.LastLoginAt, u.TwoFactorEnabled))
            .ToListAsync(ct);
        return new PagedResult<StaffSummary>(items, p, size, total);
    }

    public async Task<StaffSummary> GetAsync(Guid id, CancellationToken ct = default) => ToSummary(await FindAsync(id, ct));

    public async Task<StaffWithTemporaryPassword> CreateAsync(CreateStaffRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureStaffRole(request.Role);
        var phone = PhoneNumber.ParseMobile(request.Phone);
        await EnsureWithinStaffLimitAsync(ct);

        var user = ApplicationUser.Create(tenant.RequiredHospitalId, request.Role, phone, request.FullName, clock.GetUtcNow());
        user.Email = CleanEmail(request.Email);
        user.MustChangePassword = true;
        var temporary = passwords.Generate();
        IdentityErrors.ThrowIfFailed(await users.CreateAsync(user, temporary));
        return new StaffWithTemporaryPassword(ToSummary(user), temporary);
    }

    public async Task<StaffSummary> UpdateAsync(Guid id, UpdateStaffRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureStaffRole(request.Role);
        var user = await FindAsync(id, ct);
        var name = request.FullName?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 120)
        {
            throw new ValidationException("fullName", "Enter a name between 2 and 120 characters.");
        }

        if (user.Role != request.Role)
        {
            if (user.Id == currentUser.UserId)
            {
                throw new BusinessRuleException("cannot_change_own_role", "You cannot change your own role. Ask another management user.");
            }

            if (user.Role == UserRole.Management && user.IsActive)
            {
                await EnsureAnotherActiveManagementAsync(user.Id, ct);
            }
        }

        if (user.Role == UserRole.Doctor && request.Role != UserRole.Doctor && await db.Doctors.AnyAsync(d => d.UserId == user.Id, ct))
        {
            throw new BusinessRuleException("has_doctor_profile",
                "This person has a doctor profile. Stop their bookings and keep the role, or ask for the profile to be removed.");
        }

        var roleChanged = user.Role != request.Role;
        user.FullName = name;
        user.Email = CleanEmail(request.Email);
        user.Role = request.Role;
        IdentityErrors.ThrowIfFailed(await users.UpdateAsync(user));
        if (roleChanged)
        {
            // The old role is in their session cookie; make them sign in again with the new one.
            await sessions.EndAllForUserAsync(user.Id, "role_changed", ct: ct);
        }

        return ToSummary(user);
    }

    public async Task<StaffSummary> DisableAsync(Guid id, CancellationToken ct = default)
    {
        var user = await FindAsync(id, ct);
        if (user.Id == currentUser.UserId)
        {
            throw new BusinessRuleException("cannot_disable_self", "You cannot disable your own account.");
        }

        if (!user.IsActive)
        {
            return ToSummary(user);
        }

        if (user.Role == UserRole.Management)
        {
            await EnsureAnotherActiveManagementAsync(user.Id, ct);
        }

        user.IsActive = false;
        IdentityErrors.ThrowIfFailed(await users.UpdateAsync(user));
        // The audit entry (AccountDisabled) is written automatically with the change.
        await sessions.EndAllForUserAsync(user.Id, "account_disabled", ct: ct);
        return ToSummary(user);
    }

    public async Task<StaffSummary> EnableAsync(Guid id, CancellationToken ct = default)
    {
        var user = await FindAsync(id, ct);
        if (user.IsActive)
        {
            return ToSummary(user);
        }

        await EnsureWithinStaffLimitAsync(ct);
        if (await db.Doctors.AnyAsync(d => d.UserId == user.Id, ct))
        {
            var hospitalId = tenant.RequiredHospitalId;
            var maxDoctors = await db.Hospitals.Where(h => h.Id == hospitalId).Select(h => h.Limits.MaxDoctors).SingleAsync(ct);
            var activeDoctors = await (from d in db.Doctors join u in db.Users on d.UserId equals u.Id where u.IsActive select d).CountAsync(ct);
            if (maxDoctors is not null && activeDoctors >= maxDoctors)
            {
                throw new BusinessRuleException("doctor_limit_reached", $"Your plan allows {maxDoctors} doctors.");
            }
        }

        user.IsActive = true;
        IdentityErrors.ThrowIfFailed(await users.UpdateAsync(user));
        return ToSummary(user);
    }

    public async Task<StaffWithTemporaryPassword> ResetPasswordAsync(Guid id, CancellationToken ct = default)
    {
        var user = await FindAsync(id, ct);
        if (user.Id == currentUser.UserId)
        {
            throw new BusinessRuleException("use_change_password", "Use Change password for your own account.");
        }

        var temporary = passwords.Generate();
        var token = await users.GeneratePasswordResetTokenAsync(user);
        IdentityErrors.ThrowIfFailed(await users.ResetPasswordAsync(user, token, temporary));
        user.MustChangePassword = true;
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        IdentityErrors.ThrowIfFailed(await users.UpdateAsync(user));
        await sessions.EndAllForUserAsync(user.Id, "password_reset", ct: ct);
        await audit.RecordAsync(AuditAction.PasswordReset, "User", user.Id.ToString(), new { method = "management" }, ct);
        return new StaffWithTemporaryPassword(ToSummary(user), temporary);
    }

    public async Task<StaffSummary> ResetTwoStepAsync(Guid id, CancellationToken ct = default)
    {
        var user = await FindAsync(id, ct);
        if (user.Id == currentUser.UserId)
        {
            throw new BusinessRuleException("use_own_two_step", "Turn off two-step login for your own account from your account page.");
        }

        if (!user.TwoFactorEnabled)
        {
            throw new BusinessRuleException("two_step_off", "Two-step login is already off for this account.");
        }

        IdentityErrors.ThrowIfFailed(await users.SetTwoFactorEnabledAsync(user, false));
        // A new key, so the lost phone's app can never produce a valid code again.
        IdentityErrors.ThrowIfFailed(await users.ResetAuthenticatorKeyAsync(user));
        await sessions.EndAllForUserAsync(user.Id, "two_step_reset", ct: ct);
        await audit.RecordAsync(AuditAction.TwoStepDisabled, "User", user.Id.ToString(), new { method = "management" }, ct);
        return ToSummary(user);
    }

    private async Task<ApplicationUser> FindAsync(Guid id, CancellationToken ct) =>
        await db.Users.FirstOrDefaultAsync(u => u.Id == id && StaffRoles.Contains(u.Role), ct)
        ?? throw new NotFoundException("Staff account");

    private async Task EnsureWithinStaffLimitAsync(CancellationToken ct)
    {
        var hospitalId = tenant.RequiredHospitalId;
        var limit = await db.Hospitals.Where(h => h.Id == hospitalId).Select(h => h.Limits.MaxStaff).SingleAsync(ct);
        if (limit is null)
        {
            return;
        }

        var active = await db.Users.CountAsync(u => StaffRoles.Contains(u.Role) && u.IsActive, ct);
        if (active >= limit)
        {
            throw new BusinessRuleException("staff_limit_reached",
                $"Your plan allows {limit} active staff accounts. Disable an account or ask the platform owner to raise the limit.");
        }
    }

    /// <summary>A hospital must always keep at least one active management account, or nobody could manage it.</summary>
    private async Task EnsureAnotherActiveManagementAsync(Guid exceptUserId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Role == UserRole.Management && u.IsActive && u.Id != exceptUserId, ct))
        {
            throw new BusinessRuleException("last_management_account",
                "This is the only active management account. Add another before changing it.");
        }
    }

    private static void EnsureStaffRole(UserRole role)
    {
        if (!StaffRoles.Contains(role))
        {
            throw new ValidationException("role", "Choose Management, Manager or Doctor.");
        }
    }

    private static string? CleanEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var trimmed = email.Trim();
        var at = trimmed.IndexOf('@', StringComparison.Ordinal);
        return trimmed.Length <= 254 && at > 0 && trimmed.IndexOf('.', at) > at + 1
            ? trimmed
            : throw new ValidationException("email", "Enter a valid email address.");
    }

    internal static StaffSummary ToSummary(ApplicationUser u) =>
        new(u.Id, u.FullName, u.PhoneNumber ?? string.Empty, u.Email, u.Role, u.IsActive, u.MustChangePassword, u.CreatedAt, u.LastLoginAt, u.TwoFactorEnabled);
}
