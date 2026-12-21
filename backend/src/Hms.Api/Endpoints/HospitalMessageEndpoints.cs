using Hms.Api.Security;
using Hms.Application.Notifications;
using Hms.Domain.Notifications;

namespace Hms.Api.Endpoints;

/// <summary>Stage 7: management's outbox of the messages sent to patients.</summary>
public static class HospitalMessageEndpoints
{
    public static RouteGroupBuilder MapHospitalMessageEndpoints(this RouteGroupBuilder hospital)
    {
        ArgumentNullException.ThrowIfNull(hospital);
        var outbox = hospital.MapGroup("/admin/messages").WithTags("Hospital: messages").RequireAuthorization(Policies.Management);
        outbox.MapGet("/", (NotificationStatus? status, Guid? patientId, int? page, int? pageSize, IOutboxService service, CancellationToken ct) =>
                service.ListAsync(status, patientId, page, pageSize, ct))
            .WithName("ListMessages")
            .WithDescription("Messages sent and waiting, newest first. Bodies holding a one-time code are never shown.");
        outbox.MapPost("/{id:guid}/retry", (Guid id, IOutboxService service, CancellationToken ct) => service.RetryAsync(id, ct))
            .WithName("RetryMessage");
        return hospital;
    }
}
