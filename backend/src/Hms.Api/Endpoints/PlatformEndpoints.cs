using Hms.Application.Reports;
using Hms.Api.Auth;
using Hms.Api.Security;
using Hms.Application.Abstractions;
using Hms.Application.Platform;
using Hms.Domain.Hospitals;

namespace Hms.Api.Endpoints;

/// <summary>The platform owner's area: <c>/api/v1/platform</c>.</summary>
internal static class PlatformEndpoints
{
    public static RouteGroupBuilder MapPlatformEndpoints(this RouteGroupBuilder api)
    {
        var platform = api.MapGroup("/platform");

        var auth = platform.MapGroup("/auth").WithTags("Platform: auth");
        auth.MapPost("/login", async (LoginRequest request, AuthService service, HttpContext http, CancellationToken ct) =>
                TypedResults.Ok(await service.LoginAsync(http, request, ct)))
            .AllowAnonymous()
            .WithName("PlatformLogin")
            .WithSummary("Log in as the platform owner (phone number and password)");
        auth.MapPost("/logout", async (AuthService service, HttpContext http, CancellationToken ct) =>
            {
                await service.LogoutAsync(http, ct);
                return TypedResults.NoContent();
            })
            .RequireAuthorization(Policies.SignedIn)
            .WithName("PlatformLogout");
        auth.MapGet("/me", async (AuthService service, HttpContext http, CancellationToken ct) =>
                TypedResults.Ok(await service.GetMeAsync(http.User, ct)))
            .RequireAuthorization(Policies.SignedIn)
            .WithName("PlatformMe");
        auth.MapPost("/change-password", async (ChangePasswordRequest request, AuthService service, HttpContext http, CancellationToken ct) =>
                TypedResults.Ok(await service.ChangePasswordAsync(http, request, ct)))
            .RequireAuthorization(Policies.SignedIn)
            .WithName("PlatformChangePassword");

        platform.MapGet("/reports/overview", (IPlatformReportService service, CancellationToken ct) => service.OverviewAsync(ct))
            .WithTags("Platform: reports")
            .RequireAuthorization(Policies.PlatformOwner)
            .WithName("PlatformReport")
            .WithDescription("Every hospital's usage against its plan, as counts only. No patient or clinical details.");

        var hospitals = platform.MapGroup("/hospitals")
            .WithTags("Platform: hospitals")
            .RequireAuthorization(Policies.PlatformOwner);

        hospitals.MapGet("/", (HospitalStatus? status, string? search, int? page, int? pageSize,
                IPlatformHospitalService service, CancellationToken ct) => service.ListAsync(status, search, page, pageSize, ct))
            .WithName("ListHospitals")
            .WithSummary("List hospitals (removed ones only when asked for by status)");
        hospitals.MapGet("/{id:guid}", (Guid id, IPlatformHospitalService service, CancellationToken ct) => service.GetAsync(id, ct))
            .WithName("GetHospital");
        hospitals.MapPost("/", async (CreateHospitalRequest request, IPlatformHospitalService service, CancellationToken ct) =>
            {
                var created = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/v1/platform/hospitals/{created.Id}", created);
            })
            .WithName("CreateHospital");
        hospitals.MapPut("/{id:guid}", (Guid id, UpdateHospitalRequest request, IPlatformHospitalService service, CancellationToken ct) =>
                service.UpdateAsync(id, request, ct))
            .WithName("UpdateHospital");
        hospitals.MapPut("/{id:guid}/plan", (Guid id, ChangePlanRequest request, IPlatformHospitalService service, CancellationToken ct) =>
                service.ChangePlanAsync(id, request, ct))
            .WithName("ChangeHospitalPlan");
        hospitals.MapPost("/{id:guid}/pause", (Guid id, IPlatformHospitalService service, CancellationToken ct) => service.PauseAsync(id, ct))
            .WithName("PauseHospital");
        hospitals.MapPost("/{id:guid}/resume", (Guid id, IPlatformHospitalService service, CancellationToken ct) => service.ResumeAsync(id, ct))
            .WithName("ResumeHospital");
        hospitals.MapPost("/{id:guid}/remove", (Guid id, IPlatformHospitalService service, CancellationToken ct) => service.RemoveAsync(id, ct))
            .WithName("RemoveHospital")
            .WithDescription("Takes the hospital off the platform. Its address stops working; its data is kept.");

        hospitals.MapGet("/{id:guid}/management-accounts", (Guid id, IManagementAccountService service, CancellationToken ct) =>
                service.ListAsync(id, ct))
            .WithName("ListManagementAccounts");
        hospitals.MapPost("/{id:guid}/management-accounts", async (Guid id, CreateManagementAccountRequest request,
                IManagementAccountService service, CancellationToken ct) =>
            {
                var created = await service.CreateAsync(id, request, ct);
                return TypedResults.Created($"/api/v1/platform/hospitals/{id}/management-accounts/{created.Staff.Id}", created);
            })
            .WithName("CreateManagementAccount")
            .WithDescription("Gives a hospital a management account. Returns a temporary password once.");

        return api;
    }
}
