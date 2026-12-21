using Hms.Domain.Common;

namespace Hms.Domain.Audit;

/// <summary>What kind of event an audit entry records.</summary>
public enum AuditAction
{
    Create,
    Update,
    Delete,
    View,
    Login,
    LoginFailed,
    Logout,
    PasswordChanged,
    PasswordReset,
    AccountDisabled,
    AccountEnabled,
    RoleChanged,
    Export,
    TwoStepEnabled,
    TwoStepDisabled,
    RecoveryCodesRenewed,
}

/// <summary>
/// One line of the audit log: who did what to which record, when and from where.
/// Append-only: the database refuses any UPDATE or DELETE on the table, whoever asks.
/// </summary>
/// <remarks>
/// Belongs to a hospital, except for platform actions (null hospital). Changes hold
/// the changed fields only, before and after, never password hashes or secrets.
/// </remarks>
public sealed class AuditEntry
{
    public long Id { get; private set; }

    public Guid? HospitalId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public Guid? UserId { get; private set; }

    /// <summary>Name at the time, so the log stays readable even if the account changes later.</summary>
    public string? UserName { get; private set; }

    public string? UserRole { get; private set; }

    public AuditAction Action { get; private set; }

    public string EntityType { get; private set; } = string.Empty;

    public string? EntityId { get; private set; }

    /// <summary>JSON: for changes <c>{"field": {"before": ..., "after": ...}}</c>; otherwise extra details.</summary>
    public string? Details { get; private set; }

    public string? IpAddress { get; private set; }

    /// <summary>The request's trace id, linking the entry to server logs.</summary>
    public string? TraceId { get; private set; }

    public static AuditEntry Create(
        Guid? hospitalId, DateTimeOffset occurredAt, Guid? userId, string? userName, string? userRole,
        AuditAction action, string entityType, string? entityId, string? details, string? ipAddress, string? traceId) => new()
        {
            HospitalId = hospitalId,
            OccurredAt = occurredAt,
            UserId = userId,
            UserName = Truncate(userName, 120),
            UserRole = userRole,
            Action = action,
            EntityType = Truncate(entityType, 60) ?? string.Empty,
            EntityId = Truncate(entityId, 64),
            Details = details,
            IpAddress = Truncate(ipAddress, 64),
            TraceId = Truncate(traceId, 64),
        };

    private static string? Truncate(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..max];
}
