using Hms.Domain.Identity;

namespace Hms.Api.Auth;

public sealed record LoginRequest(string Phone, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record HospitalRef(Guid Id, string Slug, string Name);

/// <summary>The signed-in user, as the screens need it.</summary>
public sealed record MeResponse(
    Guid Id,
    string FullName,
    string Phone,
    string? Email,
    UserRole Role,
    HospitalRef? Hospital,
    bool MustChangePassword);
