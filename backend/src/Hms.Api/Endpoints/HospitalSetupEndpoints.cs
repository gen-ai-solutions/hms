using Hms.Api.Security;
using Hms.Application.Doctors;
using Hms.Application.Setup;
using Hms.Domain.Doctors;

namespace Hms.Api.Endpoints;

/// <summary>Stage 3: settings, holidays, departments, doctors, schedules and time off.</summary>
internal static class HospitalSetupEndpoints
{
    public static RouteGroupBuilder MapHospitalSetupEndpoints(this RouteGroupBuilder hospital)
    {
        MapPublic(hospital.MapGroup("/doctors").WithTags("Hospital: public").AllowAnonymous());
        hospital.MapGet("/booking-rules", (IHospitalSetupService service, CancellationToken ct) => service.GetSettingsAsync(ct))
            .AllowAnonymous()
            .WithTags("Hospital: public")
            .WithName("GetBookingRules")
            .WithSummary("Opening hours, cancellation cut-off, booking window and minimum notice, for patients");
        MapSettings(hospital.MapGroup("/admin").WithTags("Hospital: setup"));
        MapDepartments(hospital.MapGroup("/admin/departments").WithTags("Hospital: setup"));
        MapDoctors(hospital.MapGroup("/admin/doctors").WithTags("Hospital: doctors"));
        MapTimeOff(hospital.MapGroup("/admin/time-off").WithTags("Hospital: time off").RequireAuthorization(Policies.Desk));
        MapMyDoctor(hospital.MapGroup("/me/doctor").WithTags("Hospital: my work").RequireAuthorization(Policies.Doctor));
        return hospital;
    }

    private static void MapPublic(RouteGroupBuilder doctors)
    {
        doctors.MapGet("/", (Guid? departmentId, string? search, IDoctorDirectoryService service, CancellationToken ct) =>
                service.ListPublicAsync(departmentId, search, ct))
            .WithName("ListPublicDoctors")
            .WithSummary("Doctors taking bookings, for patients choosing whom to see");
        doctors.MapGet("/{id:guid}", (Guid id, IDoctorDirectoryService service, CancellationToken ct) => service.GetPublicAsync(id, ct))
            .WithName("GetPublicDoctor");
    }

    private static void MapSettings(RouteGroupBuilder admin)
    {
        admin.MapGet("/settings", (IHospitalSetupService service, CancellationToken ct) => service.GetSettingsAsync(ct))
            .RequireAuthorization(Policies.Staff)
            .WithName("GetHospitalSettings");
        admin.MapPut("/settings", (HospitalSettingsDto request, IHospitalSetupService service, CancellationToken ct) =>
                service.UpdateSettingsAsync(request, ct))
            .RequireAuthorization(Policies.Management)
            .WithName("UpdateHospitalSettings");
        admin.MapGet("/holidays", (int? year, IHospitalSetupService service, CancellationToken ct) => service.ListHolidaysAsync(year, ct))
            .RequireAuthorization(Policies.Staff)
            .WithName("ListHolidays");
        admin.MapPost("/holidays", async (CreateHolidayRequest request, IHospitalSetupService service, CancellationToken ct) =>
                TypedResults.Created("/admin/holidays", await service.AddHolidayAsync(request, ct)))
            .RequireAuthorization(Policies.Management)
            .WithName("AddHoliday");
        admin.MapDelete("/holidays/{id:guid}", async (Guid id, IHospitalSetupService service, CancellationToken ct) =>
            {
                await service.DeleteHolidayAsync(id, ct);
                return TypedResults.NoContent();
            })
            .RequireAuthorization(Policies.Management)
            .WithName("DeleteHoliday");
    }

    private static void MapDepartments(RouteGroupBuilder departments)
    {
        departments.MapGet("/", (IHospitalSetupService service, CancellationToken ct) => service.ListDepartmentsAsync(ct))
            .RequireAuthorization(Policies.Staff)
            .WithName("ListDepartmentsForStaff");
        departments.MapGet("/{id:guid}", (Guid id, IHospitalSetupService service, CancellationToken ct) => service.GetDepartmentAsync(id, ct))
            .RequireAuthorization(Policies.Staff)
            .WithName("GetDepartment");
        departments.MapPost("/", async (SaveDepartmentRequest request, IHospitalSetupService service, CancellationToken ct) =>
            {
                var created = await service.CreateDepartmentAsync(request, ct);
                return TypedResults.Created($"/admin/departments/{created.Id}", created);
            })
            .RequireAuthorization(Policies.Management)
            .WithName("CreateDepartment");
        departments.MapPut("/{id:guid}", (Guid id, SaveDepartmentRequest request, IHospitalSetupService service, CancellationToken ct) =>
                service.UpdateDepartmentAsync(id, request, ct))
            .RequireAuthorization(Policies.Management)
            .WithName("UpdateDepartment");
        departments.MapPost("/{id:guid}/deactivate", (Guid id, IHospitalSetupService service, CancellationToken ct) =>
                service.SetDepartmentActiveAsync(id, false, ct))
            .RequireAuthorization(Policies.Management)
            .WithName("DeactivateDepartment");
        departments.MapPost("/{id:guid}/activate", (Guid id, IHospitalSetupService service, CancellationToken ct) =>
                service.SetDepartmentActiveAsync(id, true, ct))
            .RequireAuthorization(Policies.Management)
            .WithName("ActivateDepartment");
        departments.MapPut("/{id:guid}/managers", (Guid id, SetManagersRequest request, IHospitalSetupService service, CancellationToken ct) =>
                service.SetManagersAsync(id, request, ct))
            .RequireAuthorization(Policies.Management)
            .WithName("SetDepartmentManagers");
    }

    private static void MapDoctors(RouteGroupBuilder doctors)
    {
        doctors.MapGet("/", (Guid? departmentId, string? search, IDoctorAdminService service, CancellationToken ct) =>
                service.ListAsync(departmentId, search, ct))
            .RequireAuthorization(Policies.Desk)
            .WithName("ListDoctorsForStaff")
            .WithDescription("Management sees every doctor; a manager only the doctors of departments assigned to them.");
        doctors.MapGet("/unassigned-accounts", (IDoctorAdminService service, CancellationToken ct) => service.ListUnassignedAccountsAsync(ct))
            .RequireAuthorization(Policies.Management)
            .WithName("ListDoctorAccountsWithoutProfile");
        doctors.MapGet("/{id:guid}", (Guid id, IDoctorAdminService service, CancellationToken ct) => service.GetAsync(id, ct))
            .RequireAuthorization(Policies.Desk)
            .WithName("GetDoctorForStaff");
        doctors.MapPost("/", async (CreateDoctorRequest request, IDoctorAdminService service, CancellationToken ct) =>
            {
                var created = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/admin/doctors/{created.Doctor.Id}", created);
            })
            .RequireAuthorization(Policies.Management)
            .WithName("CreateDoctor")
            .WithDescription("Sets up a doctor profile for an existing Doctor account, or creates the account too (temporary password returned once).");
        doctors.MapPut("/{id:guid}", (Guid id, UpdateDoctorRequest request, IDoctorAdminService service, CancellationToken ct) =>
                service.UpdateAsync(id, request, ct))
            .RequireAuthorization(Policies.Management)
            .WithName("UpdateDoctor");
        doctors.MapPut("/{id:guid}/schedule", (Guid id, SetScheduleRequest request, IDoctorAdminService service, CancellationToken ct) =>
                service.SetScheduleAsync(id, request, ct))
            .RequireAuthorization(Policies.Desk)
            .WithName("SetDoctorSchedule")
            .WithDescription("Replaces the weekly sessions (local times). Must fit the department's, else the hospital's, opening hours.");
        doctors.MapPost("/{id:guid}/time-off", async (Guid id, TimeOffRequest request, ITimeOffService service, CancellationToken ct) =>
                TypedResults.Created("/admin/time-off", await service.AddForDoctorAsync(id, request, ct)))
            .RequireAuthorization(Policies.Desk)
            .WithName("AddDoctorTimeOff")
            .WithDescription("Time off entered by a manager is approved at once.");
    }

    private static void MapTimeOff(RouteGroupBuilder timeOff)
    {
        timeOff.MapGet("/", (TimeOffStatus? status, Guid? doctorId, ITimeOffService service, CancellationToken ct) =>
                service.ListForManagersAsync(status, doctorId, ct))
            .WithName("ListTimeOff");
        timeOff.MapPost("/{id:guid}/approve", (Guid id, DecisionRequest? request, ITimeOffService service, CancellationToken ct) =>
                service.ApproveAsync(id, request ?? new DecisionRequest(null), ct))
            .WithName("ApproveTimeOff");
        timeOff.MapPost("/{id:guid}/decline", (Guid id, DecisionRequest? request, ITimeOffService service, CancellationToken ct) =>
                service.DeclineAsync(id, request ?? new DecisionRequest(null), ct))
            .WithName("DeclineTimeOff");
        timeOff.MapPost("/{id:guid}/cancel", (Guid id, ITimeOffService service, CancellationToken ct) => service.CancelAsManagerAsync(id, ct))
            .WithName("CancelTimeOff");
    }

    private static void MapMyDoctor(RouteGroupBuilder me)
    {
        me.MapGet("/", (IDoctorDirectoryService service, CancellationToken ct) => service.GetMineAsync(ct))
            .WithName("GetMyDoctorProfile")
            .WithSummary("The signed-in doctor's profile and weekly schedule");
        me.MapGet("/time-off", (ITimeOffService service, CancellationToken ct) => service.ListMineAsync(ct))
            .WithName("ListMyTimeOff");
        me.MapPost("/time-off", async (TimeOffRequest request, ITimeOffService service, CancellationToken ct) =>
                TypedResults.Created("/me/doctor/time-off", await service.RequestAsync(request, ct)))
            .WithName("RequestTimeOff");
        me.MapPost("/time-off/{id:guid}/cancel", (Guid id, ITimeOffService service, CancellationToken ct) => service.CancelMineAsync(id, ct))
            .WithName("CancelMyTimeOff");
    }
}
