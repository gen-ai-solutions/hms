using Hms.Application.Abstractions;
using Hms.Domain.Common;
using Hms.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Notifications;

/// <summary>A message as management sees it in the outbox. Sensitive bodies are never shown.</summary>
public sealed record NotificationDto(
    Guid Id, NotificationKind Kind, MessageChannel Channel, string Recipient, string Subject, string Body,
    NotificationStatus Status, DateTimeOffset SendAfter, DateTimeOffset? SentAt, int Attempts, string? LastError, DateTimeOffset CreatedAt);

/// <summary>Management's view of the messages the hospital sends, to answer "did the patient get a reminder?".</summary>
public interface IOutboxService
{
    Task<PagedResult<NotificationDto>> ListAsync(NotificationStatus? status, Guid? patientId, int? page, int? pageSize, CancellationToken ct = default);

    Task<NotificationDto> RetryAsync(Guid id, CancellationToken ct = default);
}

internal sealed class OutboxService(IHmsDbContext db, TimeProvider clock) : IOutboxService
{
    public async Task<PagedResult<NotificationDto>> ListAsync(NotificationStatus? status, Guid? patientId, int? page, int? pageSize, CancellationToken ct = default)
    {
        var size = Math.Clamp(pageSize ?? 50, 1, 200);
        var number = Math.Max(page ?? 1, 1);
        var q = db.Notifications.AsQueryable();
        if (status is { } s) q = q.Where(n => n.Status == s);
        if (patientId is { } p) q = q.Where(n => n.PatientId == p);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(n => n.CreatedAt).Skip((number - 1) * size).Take(size).ToListAsync(ct);
        return new PagedResult<NotificationDto>([.. rows.Select(ToDto)], number, size, total);
    }

    public async Task<NotificationDto> RetryAsync(Guid id, CancellationToken ct = default)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Message");
        n.Retry(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return ToDto(n);
    }

    private static NotificationDto ToDto(Notification n) => new(
        n.Id, n.Kind, n.Channel, n.Recipient, n.Subject,
        n.IsSensitive && n.Status == NotificationStatus.Pending ? "(hidden: it holds a one-time code)" : n.Body,
        n.Status, n.SendAfter, n.SentAt, n.Attempts, n.LastError, n.CreatedAt);
}
