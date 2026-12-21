using Hms.Api.Tenancy;
using Hms.Application.Hospitals;

namespace Hms.Api.Endpoints;

/// <summary>
/// Everything under <c>/api/v1/h/{hospital}</c>. The tenant middleware has already
/// resolved the hospital and refused paused or unknown ones.
/// </summary>
internal static class HospitalEndpoints
{
    public static RouteGroupBuilder MapHospitalGroup(this RouteGroupBuilder api) =>
        api.MapGroup($"/h/{{{TenantResolutionMiddleware.HospitalRouteValue}}}");

    public static RouteGroupBuilder MapPublicHospitalEndpoints(this RouteGroupBuilder hospital)
    {
        var group = hospital.MapGroup(string.Empty).WithTags("Hospital: public").AllowAnonymous();

        group.MapGet("/", (IHospitalProfileService service, CancellationToken ct) => service.GetCurrentAsync(ct))
            .WithName("GetHospitalProfile")
            .WithSummary("The hospital's public profile");
        group.MapGet("/departments", (IHospitalProfileService service, CancellationToken ct) => service.ListActiveDepartmentsAsync(ct))
            .WithName("ListPublicDepartments")
            .WithSummary("Active departments, for patients choosing where to book");

        return hospital;
    }
}
