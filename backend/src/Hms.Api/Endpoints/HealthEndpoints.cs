using Hms.Api.HealthChecks;
using Hms.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace Hms.Api.Endpoints;

/// <summary>
/// Liveness and readiness probes, following the convention container platforms use.
/// </summary>
internal static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        // Liveness: "is the process up?" Runs no checks, so a slow database never
        // makes the platform restart a healthy API.
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = HealthResponseWriter.WriteAsync,
        }).WithTags("Health");

        // Readiness: "can it serve requests?" Includes the database. Returns 503
        // when anything tagged "ready" fails, so traffic is held back until it recovers.
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(DependencyInjection.ReadinessTag),
            ResponseWriter = HealthResponseWriter.WriteAsync,
        }).WithTags("Health");

        return app;
    }
}
