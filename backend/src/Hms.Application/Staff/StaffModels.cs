using Hms.Domain.Identity;

namespace Hms.Application.Staff;

public sealed record StaffSummary(
    Guid Id, string FullName, string Phone, string? Email, UserRole Role, bool IsActive,
    bool MustChangePassword, DateTimeOffset CreatedAt, DateTimeOffset? LastLoginAt, bool TwoStepEnabled = false);

public sealed record CreateStaffRequest(string FullName, string Phone, UserRole Role, string? Email);

public sealed record UpdateStaffRequest(string FullName, UserRole Role, string? Email);

/// <summary>Returned once when an account is created or its password reset. The temporary
/// password is never stored in readable form and cannot be shown again.</summary>
public sealed record StaffWithTemporaryPassword(StaffSummary Staff, string TemporaryPassword);
