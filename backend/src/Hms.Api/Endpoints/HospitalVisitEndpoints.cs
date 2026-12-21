using Hms.Api.Security;
using Hms.Application.Visits;

namespace Hms.Api.Endpoints;

/// <summary>
/// Stage 6: the visit record. Doctors write and read clinical records; patients read their
/// own summaries; the desk sees follow-ups without clinical content. Management and managers
/// have no route to clinical notes at all.
/// </summary>
public static class HospitalVisitEndpoints
{
    public static RouteGroupBuilder MapHospitalVisitEndpoints(this RouteGroupBuilder hospital)
    {
        ArgumentNullException.ThrowIfNull(hospital);

        var doctor = hospital.MapGroup("/me/doctor").WithTags("Hospital: visit records").RequireAuthorization(Policies.Doctor);
        doctor.MapGet("/appointments/{id:guid}/visit", (Guid id, IDoctorVisitService service, CancellationToken ct) => service.GetAsync(id, ct))
            .WithName("GetVisitWorkspace")
            .WithDescription("The appointment, the patient with allergies, and the visit record so far. Logged as a view.");
        doctor.MapPut("/appointments/{id:guid}/visit", (Guid id, SaveVisitRequest request, IDoctorVisitService service, CancellationToken ct) =>
                service.SaveAsync(id, request, ct))
            .WithName("SaveVisitDraft")
            .WithDescription("Saves the whole draft. Refused with allergy_warning when a medicine matches a recorded allergy and no reason is given.");
        doctor.MapPost("/appointments/{id:guid}/visit/sign", (Guid id, IDoctorVisitService service, CancellationToken ct) => service.SignAsync(id, ct))
            .WithName("SignVisit");
        doctor.MapPost("/appointments/{id:guid}/visit/addenda", (Guid id, AddendumRequest request, IDoctorVisitService service, CancellationToken ct) =>
                service.AddAddendumAsync(id, request, ct))
            .WithName("AddVisitAddendum");
        doctor.MapGet("/patients/{id:guid}/history", (Guid id, IDoctorVisitService service, CancellationToken ct) => service.HistoryAsync(id, ct))
            .WithName("PatientHistory")
            .WithDescription("Signed visits at this hospital, for a patient who has an appointment with this doctor. Logged as a view.");
        doctor.MapGet("/unsigned", (IDoctorVisitService service, CancellationToken ct) => service.UnsignedAsync(ct))
            .WithName("UnsignedVisits")
            .WithDescription("The last 30 days' seen patients whose visit is still a draft or not written.");

        var patient = hospital.MapGroup("/me/visits").WithTags("Hospital: my visits").RequireAuthorization(Policies.Patient);
        patient.MapGet("/", (IPatientVisitService service, CancellationToken ct) => service.ListMineAsync(ct)).WithName("ListMyVisits");
        patient.MapGet("/{id:guid}", (Guid id, IPatientVisitService service, CancellationToken ct) => service.GetMineAsync(id, ct)).WithName("GetMyVisit");

        hospital.MapGet("/desk/follow-ups", (DateOnly? from, DateOnly? to, IFollowUpService service, CancellationToken ct) => service.ListAsync(from, to, ct))
            .WithTags("Hospital: front desk")
            .RequireAuthorization(Policies.Desk)
            .WithName("FollowUpsDue")
            .WithDescription("Follow-ups due (default: the last 30 days and the next 14), and whether each is booked. No clinical content.");
        return hospital;
    }
}
