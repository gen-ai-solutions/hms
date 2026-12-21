using Hms.Api.Auth;
using Hms.Api.Security;
using Hms.Application.Accounts;
using Hms.Application.Audit;
using Hms.Application.Patients;
using Hms.Application.Staff;
using Hms.Domain.Audit;
using Hms.Domain.Identity;
using Hms.Domain.Patients;

namespace Hms.Api.Endpoints;

/// <summary>Accounts inside a hospital: sign-up, login, password reset, a patient's own
/// records, staff management and the audit log.</summary>
internal static class HospitalAccountEndpoints
{
    public static RouteGroupBuilder MapHospitalAccountEndpoints(this RouteGroupBuilder hospital)
    {
        MapAuth(hospital.MapGroup("/auth").WithTags("Hospital: auth"));
        MapMyPatients(hospital.MapGroup("/me/patients").WithTags("Hospital: my records").RequireAuthorization(Policies.Patient));
        MapStaff(hospital.MapGroup("/staff").WithTags("Hospital: staff").RequireAuthorization(Policies.Management));

        hospital.MapGet("/allergens", () => AllergenCatalog.All)
            .AllowAnonymous()
            .WithTags("Hospital: public")
            .WithName("ListAllergens")
            .WithSummary("The coded allergy list used on patient records");

        hospital.MapGet("/audit", (DateTimeOffset? from, DateTimeOffset? to, Guid? userId, string? entityType, string? entityId,
                AuditAction? action, int? page, int? pageSize, IAuditQueryService service, CancellationToken ct) =>
                service.SearchAsync(new AuditQuery(from, to, userId, entityType, entityId, action, page, pageSize), ct))
            .RequireAuthorization(Policies.Management)
            .WithTags("Hospital: audit")
            .WithName("SearchAuditLog")
            .WithSummary("Search the hospital's audit log (newest first)");

        return hospital;
    }

    private static void MapAuth(RouteGroupBuilder auth)
    {
        auth.MapPost("/register", async (RegisterPatientRequest request, IPatientRegistrationService registration,
                AuthService authService, HttpContext http, CancellationToken ct) =>
            {
                await registration.RegisterAsync(request, ct);
                // Signed straight in after signing up.
                var me = (await authService.LoginAsync(http, new LoginRequest(request.Phone, request.Password), ct)).Me!;
                return TypedResults.Created("/api/v1/h/me", me);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimits.Auth)
            .WithName("RegisterPatient")
            .WithSummary("Create a patient account (phone number and password) and sign in");
        AuthEndpoints.MapLogin(auth, "Hospital");
        AuthEndpoints.MapTwoStep(auth, "Hospital");
        auth.MapPost("/logout", async (AuthService service, HttpContext http, CancellationToken ct) =>
            {
                await service.LogoutAsync(http, ct);
                return TypedResults.NoContent();
            })
            .RequireAuthorization(Policies.SignedIn)
            .WithName("HospitalLogout");
        auth.MapGet("/me", async (AuthService service, HttpContext http, CancellationToken ct) =>
                TypedResults.Ok(await service.GetMeAsync(http.User, ct)))
            .RequireAuthorization(Policies.SignedIn)
            .WithName("HospitalMe");
        auth.MapPost("/change-password", async (ChangePasswordRequest request, AuthService service, HttpContext http, CancellationToken ct) =>
                TypedResults.Ok(await service.ChangePasswordAsync(http, request, ct)))
            .RequireAuthorization(Policies.SignedIn)
            .WithName("HospitalChangePassword");
        auth.MapPost("/forgot-password", async (ForgotPasswordRequest request, IPasswordResetService service, CancellationToken ct) =>
            {
                await service.RequestAsync(request, ct);
                return TypedResults.Accepted((string?)null);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimits.ResetCodes)
            .WithName("ForgotPassword")
            .WithDescription("Always answers 202, whether or not the number has an account.");
        auth.MapPost("/reset-password", async (ResetPasswordRequest request, IPasswordResetService service, CancellationToken ct) =>
            {
                await service.ResetAsync(request, ct);
                return TypedResults.NoContent();
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimits.Auth)
            .WithName("ResetPassword")
            .WithSummary("Choose a new password with the code that was sent");
    }

    private static void MapMyPatients(RouteGroupBuilder me)
    {
        me.MapGet("/", (IMyPatientsService service, CancellationToken ct) => service.ListAsync(ct))
            .WithName("ListMyPatients")
            .WithSummary("The signed-in patient and the family members they look after");
        me.MapPost("/", async (AddFamilyMemberRequest request, IMyPatientsService service, CancellationToken ct) =>
            {
                var created = await service.AddFamilyMemberAsync(request, ct);
                return TypedResults.Created($"/me/patients/{created.Id}", created);
            })
            .WithName("AddFamilyMember");
        me.MapGet("/{id:guid}", (Guid id, IMyPatientsService service, CancellationToken ct) => service.GetAsync(id, ct))
            .WithName("GetMyPatient");
        me.MapPut("/{id:guid}", (Guid id, UpdatePatientRequest request, IMyPatientsService service, CancellationToken ct) =>
                service.UpdateAsync(id, request, ct))
            .WithName("UpdateMyPatient");
    }

    private static void MapStaff(RouteGroupBuilder staff)
    {
        staff.MapGet("/", (UserRole? role, bool? active, string? search, int? page, int? pageSize, IStaffService service, CancellationToken ct) =>
                service.ListAsync(role, active, search, page, pageSize, ct))
            .WithName("ListStaff");
        staff.MapGet("/{id:guid}", (Guid id, IStaffService service, CancellationToken ct) => service.GetAsync(id, ct))
            .WithName("GetStaff");
        staff.MapPost("/", async (CreateStaffRequest request, IStaffService service, CancellationToken ct) =>
            {
                var created = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/staff/{created.Staff.Id}", created);
            })
            .WithName("CreateStaff")
            .WithDescription("Returns a temporary password once. The person must change it at first login.");
        staff.MapPut("/{id:guid}", (Guid id, UpdateStaffRequest request, IStaffService service, CancellationToken ct) =>
                service.UpdateAsync(id, request, ct))
            .WithName("UpdateStaff");
        staff.MapPost("/{id:guid}/disable", (Guid id, IStaffService service, CancellationToken ct) => service.DisableAsync(id, ct))
            .WithName("DisableStaff");
        staff.MapPost("/{id:guid}/enable", (Guid id, IStaffService service, CancellationToken ct) => service.EnableAsync(id, ct))
            .WithName("EnableStaff");
        staff.MapPost("/{id:guid}/reset-two-step", (Guid id, IStaffService service, CancellationToken ct) => service.ResetTwoStepAsync(id, ct))
            .WithName("ResetStaffTwoStep")
            .WithDescription("Turns off the colleague's two-step login and logs them out everywhere (lost phone).");
        staff.MapPost("/{id:guid}/reset-password", (Guid id, IStaffService service, CancellationToken ct) => service.ResetPasswordAsync(id, ct))
            .WithName("ResetStaffPassword")
            .WithDescription("Sets a new temporary password (shown once) and logs the person out everywhere.");
    }
}
