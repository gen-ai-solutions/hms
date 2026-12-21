using Hms.Api.Security;
using Hms.Application.Booking;
using Hms.Application.Patients;
using Hms.Domain.Appointments;

namespace Hms.Api.Endpoints;

/// <summary>Stage 4: free slots, patients' own bookings, and the front desk.</summary>
internal static class HospitalBookingEndpoints
{
    public static RouteGroupBuilder MapHospitalBookingEndpoints(this RouteGroupBuilder hospital)
    {
        hospital.MapGet("/doctors/{id:guid}/slots", (Guid id, DateOnly? from, int? days, IPatientBookingService service, CancellationToken ct) =>
                service.SlotsAsync(id, from, days, ct))
            .AllowAnonymous()
            .WithTags("Hospital: public")
            .WithName("ListDoctorSlots")
            .WithSummary("Free slots patients can book (up to 14 days per call)");

        MapMine(hospital.MapGroup("/me/appointments").WithTags("Hospital: my appointments").RequireAuthorization(Policies.Patient));
        MapDesk(hospital.MapGroup("/desk").WithTags("Hospital: front desk").RequireAuthorization(Policies.Desk));
        return hospital;
    }

    private static void MapMine(RouteGroupBuilder me)
    {
        me.MapGet("/", (string? scope, IPatientBookingService service, CancellationToken ct) => service.ListMineAsync(scope != "past", ct))
            .WithName("ListMyAppointments")
            .WithDescription("scope=upcoming (default) or past, for every patient this account looks after.");
        me.MapPost("/", async (BookRequest request, IPatientBookingService service, CancellationToken ct) =>
            {
                var booked = await service.BookAsync(request, ct);
                return TypedResults.Created($"/me/appointments/{booked.Id}", booked);
            })
            .WithName("BookAppointment");
        me.MapPost("/{id:guid}/cancel", (Guid id, CancelRequest? request, IPatientBookingService service, CancellationToken ct) =>
                service.CancelAsync(id, request ?? new CancelRequest(null), ct))
            .WithName("CancelMyAppointment");
        me.MapPost("/{id:guid}/reschedule", (Guid id, RescheduleRequest request, IPatientBookingService service, CancellationToken ct) =>
                service.RescheduleAsync(id, request, ct))
            .WithName("RescheduleMyAppointment");
    }

    private static void MapDesk(RouteGroupBuilder desk)
    {
        desk.MapGet("/appointments", (DateOnly? date, Guid? doctorId, Guid? departmentId, AppointmentStatus? status,
                IDeskService service, CancellationToken ct) => service.ListDayAsync(date, doctorId, departmentId, status, ct))
            .WithName("ListDayAppointments")
            .WithDescription("One day's appointments (default today in the hospital's time zone).");
        desk.MapPost("/appointments", async (BookRequest request, IDeskService service, CancellationToken ct) =>
            {
                var booked = await service.BookAsync(request, ct);
                return TypedResults.Created($"/desk/appointments/{booked.Id}", booked);
            })
            .WithName("DeskBookAppointment");
        desk.MapPost("/appointments/{id:guid}/cancel", (Guid id, CancelRequest request, IDeskService service, CancellationToken ct) =>
                service.CancelAsync(id, request, ct))
            .WithName("DeskCancelAppointment");
        desk.MapPost("/appointments/{id:guid}/reschedule", (Guid id, RescheduleRequest request, IDeskService service, CancellationToken ct) =>
                service.RescheduleAsync(id, request, ct))
            .WithName("DeskRescheduleAppointment");
        desk.MapGet("/attention", (IDeskService service, CancellationToken ct) => service.NeedsAttentionAsync(ct))
            .WithName("AppointmentsNeedingAttention")
            .WithDescription("Upcoming appointments that clash with approved time off or a holiday, or whose doctor stopped taking bookings.");
        desk.MapGet("/doctors/{id:guid}/slots", (Guid id, DateOnly? from, int? days, IDeskService service, CancellationToken ct) =>
                service.SlotsAsync(id, from, days, ct))
            .WithName("DeskListDoctorSlots")
            .WithDescription("Free slots without the online minimum notice, up to 90 days ahead.");

        desk.MapGet("/patients", (string? search, IDeskService service, CancellationToken ct) => service.SearchPatientsAsync(search, ct))
            .WithName("SearchPatients");
        desk.MapPost("/patients", async (RegisterDeskPatientRequest request, IDeskService service, CancellationToken ct) =>
            {
                var created = await service.RegisterPatientAsync(request, ct);
                return TypedResults.Created($"/desk/patients/{created.Id}", created);
            })
            .WithName("RegisterPatientAtDesk")
            .WithDescription("A patient record without a login (walk-in or phone booking).");
        desk.MapGet("/patients/{id:guid}", (Guid id, IDeskService service, CancellationToken ct) => service.GetPatientAsync(id, ct))
            .WithName("GetPatientAtDesk");
        desk.MapPut("/patients/{id:guid}", (Guid id, UpdatePatientRequest request, IDeskService service, CancellationToken ct) =>
                service.UpdatePatientAsync(id, request, ct))
            .WithName("UpdatePatientAtDesk");
        desk.MapGet("/patients/{id:guid}/appointments", (Guid id, IDeskService service, CancellationToken ct) =>
                service.ListPatientAppointmentsAsync(id, ct))
            .WithName("ListPatientAppointmentsAtDesk");
        desk.MapPost("/patients/{id:guid}/reset-password", (Guid id, IDeskService service, CancellationToken ct) =>
                service.ResetPatientPasswordAsync(id, ct))
            .WithName("ResetPatientPasswordAtDesk")
            .WithDescription("For a patient who cannot receive a reset code: a temporary password, shown once, to hand over in person.");
        desk.MapPost("/patients/{id:guid}/online-access", (Guid id, IDeskService service, CancellationToken ct) =>
                service.GiveOnlineAccessAsync(id, ct))
            .WithName("GiveOnlineAccessAtDesk")
            .WithDescription("Creates a login for a record the desk registered: a temporary password, shown once, to hand over in person.");
    }
}
