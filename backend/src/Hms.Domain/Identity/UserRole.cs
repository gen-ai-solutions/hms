namespace Hms.Domain.Identity;

/// <summary>
/// The five kinds of login. Each user has exactly one role; the role decides which
/// screens and endpoints they can use. Stored as text so the database stays readable.
/// </summary>
public enum UserRole
{
    /// <summary>Runs the platform and its hospitals. Never sees patient records.</summary>
    PlatformOwner,

    /// <summary>A hospital's leadership and admin: setup, staff, reports, audit log. No clinical notes.</summary>
    Management,

    /// <summary>Front desk lead or department head: schedules, desk booking, check-in, queue. No clinical notes.</summary>
    Manager,

    /// <summary>Consultants and medical officers: own day, queue, visit records of their own patients.</summary>
    Doctor,

    /// <summary>Anyone booking care.</summary>
    Patient,
}

public static class UserRoleExtensions
{
    /// <summary>Hospital staff roles (everything except patients and the platform owner).</summary>
    public static bool IsStaff(this UserRole role) =>
        role is UserRole.Management or UserRole.Manager or UserRole.Doctor;
}
