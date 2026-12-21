using System.Text.Json;
using Hms.Application.Abstractions;
using Hms.Domain.Audit;
using Microsoft.Extensions.DependencyInjection;

namespace Hms.Infrastructure.Auditing;

/// <summary>
/// Builds audit entries with the "who, where, when" filled in from the current request.
/// Optional services are looked up rather than injected so background jobs, which have
/// no signed-in user or HTTP request, can still write entries.
/// </summary>
internal sealed class AuditContext(IServiceProvider services, ITenantContext tenant, TimeProvider clock)
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public AuditEntry Create(AuditAction action, string entityType, string? entityId, object? details)
    {
        var user = services.GetService<ICurrentUser>();
        var request = services.GetService<IRequestContext>();
        var signedIn = user?.IsAuthenticated == true;
        return AuditEntry.Create(
            hospitalId: tenant.HospitalId,
            occurredAt: clock.GetUtcNow(),
            userId: signedIn ? user!.UserId : null,
            userName: signedIn ? user!.FullName : null,
            userRole: signedIn ? user!.Role?.ToString() : null,
            action,
            entityType,
            entityId,
            details switch
            {
                null => null,
                string s => s,
                _ => JsonSerializer.Serialize(details, JsonOptions),
            },
            request?.IpAddress,
            request?.TraceId);
    }
}
