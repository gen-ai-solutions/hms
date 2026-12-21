using Hms.Domain.Common;
using Hms.Domain.Identity;
using Microsoft.AspNetCore.Identity;

namespace Hms.Application.Identity;

/// <summary>
/// A login. ASP.NET Core Identity stores the password hash, lockout state and security
/// stamp; we add the hospital, role and profile fields.
/// </summary>
/// <remarks>
/// The phone number is the login. Identity requires a globally unique user name, so the
/// user name is <c>{hospital id}:{phone}</c> (or <c>platform:{phone}</c>): one phone number can
/// therefore have a separate account at each hospital, as the plan's default requires,
/// but never two accounts at the same hospital.
/// </remarks>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public const string PlatformPrefix = "platform";

    /// <summary>Null only for the platform owner.</summary>
    public Guid? HospitalId { get; set; }

    public UserRole Role { get; set; }

    public string FullName { get; set; } = string.Empty;

    /// <summary>False when management has disabled the account. Disabled users cannot log in.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Set for accounts created with a temporary password; the user must choose a new one first.</summary>
    public bool MustChangePassword { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastLoginAt { get; set; }

    public static string UserNameFor(Guid? hospitalId, PhoneNumber phone) =>
        $"{(hospitalId?.ToString("N") ?? PlatformPrefix)}:{phone.Value}";

    public static ApplicationUser Create(Guid? hospitalId, UserRole role, PhoneNumber phone, string fullName, DateTimeOffset now)
    {
        var name = fullName?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 120)
        {
            throw new ValidationException("fullName", "Enter a name between 2 and 120 characters.");
        }

        if ((role == UserRole.PlatformOwner) != (hospitalId is null))
        {
            throw new InvalidOperationException("Only the platform owner has no hospital.");
        }

        return new ApplicationUser
        {
            Id = Guid.CreateVersion7(),
            HospitalId = hospitalId,
            Role = role,
            FullName = name,
            UserName = UserNameFor(hospitalId, phone),
            PhoneNumber = phone.Value,
            PhoneNumberConfirmed = false,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now,
        };
    }
}
