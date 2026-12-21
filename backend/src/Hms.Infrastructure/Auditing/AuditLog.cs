using Hms.Application.Abstractions;
using Hms.Domain.Audit;
using Hms.Infrastructure.Persistence;

namespace Hms.Infrastructure.Auditing;

internal sealed class AuditLog(HmsDbContext db, AuditContext context) : IAuditLog
{
    public void Add(AuditAction action, string entityType, string? entityId, object? details = null) =>
        db.AuditEntries.Add(context.Create(action, entityType, entityId, details));

    public async Task RecordAsync(AuditAction action, string entityType, string? entityId, object? details = null, CancellationToken ct = default)
    {
        Add(action, entityType, entityId, details);
        await db.SaveChangesAsync(ct);
    }
}
