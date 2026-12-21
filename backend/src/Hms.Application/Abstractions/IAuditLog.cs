using Hms.Domain.Audit;

namespace Hms.Application.Abstractions;

/// <summary>
/// Writes explicit audit entries: views of patient records and account events
/// (logins, password changes). Creates, changes and deletes of auditable records are
/// logged automatically when they are saved; this is for everything else.
/// </summary>
public interface IAuditLog
{
    /// <summary>Adds an entry to be saved with the next SaveChanges (same transaction as the work).</summary>
    void Add(AuditAction action, string entityType, string? entityId, object? details = null);

    /// <summary>Adds an entry and saves it now (for events with no other change to save, such as a view or a failed login).</summary>
    Task RecordAsync(AuditAction action, string entityType, string? entityId, object? details = null, CancellationToken ct = default);
}

/// <summary>Where the current request came from, for the audit log.</summary>
public interface IRequestContext
{
    string? IpAddress { get; }

    string? TraceId { get; }
}
