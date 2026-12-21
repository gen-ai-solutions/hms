using System.Security.Claims;
using Hms.Api.Errors;
using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Domain.Hospitals;
using Microsoft.AspNetCore.Authorization;

namespace Hms.Api.Tenancy;

/// <summary>
/// Chooses whose data a request may touch, before any endpoint runs.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>/api/v1/h/{hospital}/...</c>: looks the hospital up by its address name.
/// Unknown or removed → 404; paused → 403 <c>hospital_paused</c>. A signed-in user must
/// belong to that hospital (403 <c>wrong_hospital</c> otherwise): a session from one
/// hospital can never be used at another, and the platform owner cannot use hospital
/// endpoints at all.</item>
/// <item><c>/api/v1/platform/...</c>: the platform scope (no hospital data visible).</item>
/// <item>Anything else: no scope, so hospital-owned data stays invisible.</item>
/// </list>
/// </remarks>
internal sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public const string HospitalRouteValue = "hospital";

    public async Task InvokeAsync(HttpContext context, ITenantContext tenant, IHospitalDirectory directory)
    {
        if (context.Request.RouteValues.TryGetValue(HospitalRouteValue, out var raw) && raw is string slug)
        {
            var hospital = await directory.FindBySlugAsync(slug, context.RequestAborted);
            if (hospital is null || hospital.Status == HospitalStatus.Removed)
            {
                await Problems.WriteAsync(context, StatusCodes.Status404NotFound, "hospital_not_found",
                    "There is no hospital at this address.");
                return;
            }

            if (hospital.Status == HospitalStatus.Paused)
            {
                await Problems.WriteAsync(context, StatusCodes.Status403Forbidden, "hospital_paused",
                    "This hospital's service is paused. Please contact the hospital directly.");
                return;
            }

            if (context.User.Identity?.IsAuthenticated == true
                && context.User.FindFirst(HmsClaims.HospitalId)?.Value != hospital.Id.ToString())
            {
                // Public pages (allow anonymous) simply ignore a session from elsewhere;
                // anything that needs a login refuses it.
                if (context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
                {
                    context.User = new ClaimsPrincipal(new ClaimsIdentity());
                }
                else
                {
                    await Problems.WriteAsync(context, StatusCodes.Status403Forbidden, "wrong_hospital",
                        "You are signed in to a different hospital. Log out and sign in here.");
                    return;
                }
            }

            tenant.UseHospital(hospital);
        }
        else if (context.Request.Path.StartsWithSegments("/api/v1/platform", StringComparison.OrdinalIgnoreCase))
        {
            tenant.UsePlatform();
        }

        await next(context);
    }
}
