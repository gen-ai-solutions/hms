using System.Text.Json;
using Hms.Application.Abstractions;
using Hms.Domain.Audit;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Audit;

public sealed record AuditEntryDto(
    long Id, DateTimeOffset OccurredAt, Guid? UserId, string? UserName, string? UserRole, AuditAction Action,
    string EntityType, string? EntityId, JsonElement? Details, string? IpAddress);

public sealed record AuditQuery(
    DateTimeOffset? From, DateTimeOffset? To, Guid? UserId, string? EntityType, string? EntityId, AuditAction? Action, int? Page, int? PageSize);

/// <summary>Management's search of their hospital's audit log. Read-only by design.</summary>
public interface IAuditQueryService
{
    Task<PagedResult<AuditEntryDto>> SearchAsync(AuditQuery query, CancellationToken ct = default);
}

internal sealed class AuditQueryService(IHmsDbContext db) : IAuditQueryService
{
    public async Task<PagedResult<AuditEntryDto>> SearchAsync(AuditQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (page, size) = Paging.Normalize(query.Page, query.PageSize);
        var q = db.AuditEntries.AsNoTracking();
        if (query.From is { } from) q = q.Where(e => e.OccurredAt >= from);
        if (query.To is { } to) q = q.Where(e => e.OccurredAt < to);
        if (query.UserId is { } user) q = q.Where(e => e.UserId == user);
        if (!string.IsNullOrWhiteSpace(query.EntityType)) q = q.Where(e => e.EntityType == query.EntityType);
        if (!string.IsNullOrWhiteSpace(query.EntityId)) q = q.Where(e => e.EntityId == query.EntityId);
        if (query.Action is { } action) q = q.Where(e => e.Action == action);

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(e => e.Id).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var items = rows.Select(e => new AuditEntryDto(e.Id, e.OccurredAt, e.UserId, e.UserName, e.UserRole, e.Action,
            e.EntityType, e.EntityId, ParseDetails(e.Details), e.IpAddress)).ToList();
        return new PagedResult<AuditEntryDto>(items, page, size, total);
    }

    private static JsonElement? ParseDetails(string? details)
    {
        if (string.IsNullOrEmpty(details)) return null;
        using var doc = JsonDocument.Parse(details);
        return doc.RootElement.Clone();
    }
}
