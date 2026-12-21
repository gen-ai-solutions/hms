using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Domain.Audit;
using Hms.Domain.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Accounts;

public interface IPasswordResetService
{
    /// <summary>Sends a code if the account exists. Always looks the same to the caller,
    /// so it cannot be used to find out which numbers have accounts.</summary>
    Task RequestAsync(ForgotPasswordRequest request, CancellationToken ct = default);

    Task ResetAsync(ResetPasswordRequest request, CancellationToken ct = default);
}

internal sealed class PasswordResetService(
    IHmsDbContext db,
    UserManager<ApplicationUser> users,
    ITenantContext tenant,
    IPasswordResetNotifier notifier,
    ISessionRevoker sessions,
    IAuditLog audit,
    TimeProvider clock) : IPasswordResetService
{
    /// <summary>At most this many codes per account per hour, so nobody can flood someone's phone.</summary>
    public const int MaxCodesPerHour = 3;

    public async Task RequestAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!PhoneNumber.TryParse(request.Phone, out var phone))
        {
            throw new ValidationException("phone", "Enter a valid phone number, for example 0300 1234567.");
        }

        var user = await users.FindByNameAsync(ApplicationUser.UserNameFor(tenant.RequiredHospitalId, phone!));
        if (user is null || !user.IsActive)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var recent = await db.PasswordResetCodes.CountAsync(c => c.UserId == user.Id && c.CreatedAt > now.AddHours(-1), ct);
        if (recent >= MaxCodesPerHour)
        {
            return;
        }

        var (entity, code) = PasswordResetCode.Issue(user.Id, now);
        db.PasswordResetCodes.Add(entity);
        await db.SaveChangesAsync(ct);
        await notifier.SendAsync(user, code, PasswordResetCode.ValidFor, ct);
    }

    public async Task ResetAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var invalid = new ValidationException("code", "This code is wrong or has expired. Request a new one.");
        if (!PhoneNumber.TryParse(request.Phone, out var phone))
        {
            throw invalid;
        }

        var user = await users.FindByNameAsync(ApplicationUser.UserNameFor(tenant.RequiredHospitalId, phone!));
        if (user is null || !user.IsActive)
        {
            throw invalid;
        }

        // Check the new password first, so a too-weak choice does not use up the code.
        foreach (var validator in users.PasswordValidators)
        {
            var check = await validator.ValidateAsync(users, user, request.NewPassword ?? string.Empty);
            if (!check.Succeeded)
            {
                throw IdentityErrors.ToValidation(check, "newPassword");
            }
        }

        var now = clock.GetUtcNow();
        var latest = await db.PasswordResetCodes
            .Where(c => c.UserId == user.Id && c.UsedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);
        var matched = latest?.TryUse(request.Code, now) == true;
        await db.SaveChangesAsync(ct); // keep the attempt count even when the code is wrong
        if (!matched)
        {
            throw invalid;
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, request.NewPassword ?? string.Empty);
        if (!result.Succeeded)
        {
            throw IdentityErrors.ToValidation(result, "newPassword");
        }

        // A successful reset also clears a lockout and ends every existing session.
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        user.MustChangePassword = false;
        await users.UpdateAsync(user);
        await sessions.EndAllForUserAsync(user.Id, "password_reset", ct: ct);
        await audit.RecordAsync(AuditAction.PasswordReset, "User", user.Id.ToString(), new { method = "code" }, ct);
    }
}
