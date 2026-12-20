using Hms.Application.SystemStatus;

namespace Hms.Api.Endpoints;

/// <summary>Endpoints that describe the system itself.</summary>
internal static class SystemEndpoints
{
    public static RouteGroupBuilder MapSystemEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/system").WithTags("System");

        group.MapGet("/info", (ISystemInfoService service) => TypedResults.Ok(service.GetSystemInfo()))
            .WithName("GetSystemInfo")
            .WithSummary("Product name, build version and server time")
            .WithDescription("Public. Used by the screens to show which build is running.");

        return api;
    }
}
