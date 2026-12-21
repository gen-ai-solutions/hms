using Hms.Domain.Identity;

namespace Hms.Application.Abstractions;

/// <summary>Who is making the current request, read from the session cookie's claims.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid? UserId { get; }

    UserRole? Role { get; }

    /// <summary>The hospital the user belongs to; null for the platform owner.</summary>
    Guid? HospitalId { get; }

    /// <summary>The user's name as it was at login, for the audit log.</summary>
    string? FullName { get; }

    Guid RequiredUserId => UserId ?? throw new InvalidOperationException("No user is signed in.");
}
