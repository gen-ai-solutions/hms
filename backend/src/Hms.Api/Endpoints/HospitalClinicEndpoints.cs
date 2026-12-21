using Hms.Api.Security;
using Hms.Application.Clinic;

namespace Hms.Api.Endpoints;

/// <summary>Stage 5: the clinic day. Check-in, walk-ins, fees, no-shows, queues and the doctor's day.</summary>
public static class HospitalClinicEndpoints
{
    public static RouteGroupBuilder MapHospitalClinicEndpoints(this RouteGroupBuilder hospital)
    {
        ArgumentNullException.ThrowIfNull(hospital);

        // The waiting-room screen: token numbers only, so it can hang on a wall without a login.
        hospital.MapGet("/queue-board", (Guid? departmentId, IClinicDeskService service, CancellationToken ct) =>
                service.BoardAsync(departmentId, ct))
            .WithTags("Hospital: public")
            .WithName("QueueBoard")
            .WithDescription("Today's token numbers per doctor (now seeing, next three, how many waiting). No names.");

        MapDesk(hospital.MapGroup("/desk").WithTags("Hospital: clinic day").RequireAuthorization(Policies.Desk));
        MapDoctor(hospital.MapGroup("/me/doctor").WithTags("Hospital: my work").RequireAuthorization(Policies.Doctor));
        return hospital;
    }

    private static void MapDesk(RouteGroupBuilder desk)
    {
        desk.MapPost("/appointments/{id:guid}/check-in", (Guid id, CheckInRequest? request, IClinicDeskService service, CancellationToken ct) =>
                service.CheckInAsync(id, request ?? new CheckInRequest(), ct))
            .WithName("CheckIn")
            .WithDescription("The patient has arrived: gives the next token for that doctor today. Optionally records the fee as paid.");
        desk.MapPost("/appointments/{id:guid}/undo-check-in", (Guid id, IClinicDeskService service, CancellationToken ct) =>
                service.UndoCheckInAsync(id, ct))
            .WithName("UndoCheckIn");
        desk.MapPost("/appointments/{id:guid}/no-show", (Guid id, IClinicDeskService service, CancellationToken ct) =>
                service.MarkNoShowAsync(id, ct))
            .WithName("MarkNoShow");
        desk.MapPost("/no-shows", (IClinicDeskService service, CancellationToken ct) => service.MarkRemainingNoShowsAsync(ct))
            .WithName("MarkRemainingNoShows")
            .WithDescription("Marks every booked appointment of today whose time has ended as a no-show.");
        desk.MapPost("/appointments/{id:guid}/payment", (Guid id, PaymentRequest request, IClinicDeskService service, CancellationToken ct) =>
                service.RecordPaymentAsync(id, request, ct))
            .WithName("RecordPayment");
        desk.MapPost("/appointments/{id:guid}/waive-fee", (Guid id, WaiveFeeRequest request, IClinicDeskService service, CancellationToken ct) =>
                service.WaiveFeeAsync(id, request, ct))
            .WithName("WaiveFee");
        desk.MapPost("/walk-ins", async (WalkInRequest request, IClinicDeskService service, CancellationToken ct) =>
            {
                var added = await service.WalkInAsync(request, ct);
                return TypedResults.Created($"/desk/appointments/{added.Id}", added);
            })
            .WithName("AddWalkIn")
            .WithDescription("Adds a patient straight to a doctor's queue today, with a token and no slot.");
        desk.MapGet("/queues", (Guid? departmentId, IClinicDeskService service, CancellationToken ct) =>
                service.QueuesAsync(departmentId, ct))
            .WithName("TodaysQueues");
    }

    private static void MapDoctor(RouteGroupBuilder me)
    {
        me.MapGet("/day", (DateOnly? date, IDoctorDayService service, CancellationToken ct) => service.TodayAsync(date, ct))
            .WithName("MyDay")
            .WithDescription("Now seeing, the queue in token order, not yet arrived, and finished.");
        me.MapPost("/queue/next", (IDoctorDayService service, CancellationToken ct) => service.CallNextAsync(ct))
            .WithName("CallNextPatient");
        me.MapPost("/appointments/{id:guid}/start", (Guid id, IDoctorDayService service, CancellationToken ct) => service.StartAsync(id, ct))
            .WithName("StartConsultation")
            .WithDescription("Calls one waiting patient out of turn.");
        me.MapPost("/appointments/{id:guid}/complete", (Guid id, IDoctorDayService service, CancellationToken ct) => service.CompleteAsync(id, ct))
            .WithName("CompleteConsultation");
    }
}
