using Hms.Application.Identity;
using Hms.Domain.Identity;
using Microsoft.AspNetCore.Authorization;

namespace Hms.Api.Security;

/// <summary>
/// Authorization policy names. Every endpoint states which policy it needs; checks happen
/// on the server, never only by hiding buttons in the screens.
/// </summary>
internal static class Policies
{
    /// <summary>Any signed-in user, even one who must still change a temporary password.
    /// Only for "who am I", log out and change password.</summary>
    public const string SignedIn = "signed-in";

    public const string PlatformOwner = "platform-owner";

    /// <summary>Any account of the hospital in the address (the tenant middleware has
    /// already refused accounts of other hospitals).</summary>
    public const string HospitalUser = "hospital-user";

    /// <summary>Management, managers and doctors.</summary>
    public const string Staff = "staff";

    /// <summary>Hospital management: staff accounts, settings, reports and the audit log.
    /// Never clinical notes.</summary>
    public const string Management = "management";

    /// <summary>The front desk and supervisors (managers). Management may also do desk work.</summary>
    public const string Desk = "desk";

    public const string Doctor = "doctor";

    public const string Patient = "patient";

    public static void Register(AuthorizationOptions options)
    {
        options.AddPolicy(SignedIn, p => p.RequireAuthenticatedUser());
        options.AddPolicy(PlatformOwner, p => Role(p, UserRole.PlatformOwner));
        options.AddPolicy(HospitalUser, p => Role(p, UserRole.Management, UserRole.Manager, UserRole.Doctor, UserRole.Patient));
        options.AddPolicy(Staff, p => Role(p, UserRole.Management, UserRole.Manager, UserRole.Doctor));
        options.AddPolicy(Management, p => Role(p, UserRole.Management));
        options.AddPolicy(Desk, p => Role(p, UserRole.Manager, UserRole.Management));
        options.AddPolicy(Doctor, p => Role(p, UserRole.Doctor));
        options.AddPolicy(Patient, p => Role(p, UserRole.Patient));
    }

    private static void Role(AuthorizationPolicyBuilder policy, params UserRole[] roles) =>
        policy.RequireAuthenticatedUser()
            .RequireClaim(HmsClaims.Role, roles.Select(r => r.ToString()))
            .AddRequirements(new PasswordChangedRequirement());
}

/// <summary>Fails while the user still has to replace a temporary password.</summary>
internal sealed class PasswordChangedRequirement : IAuthorizationRequirement;

internal sealed class PasswordChangedHandler : AuthorizationHandler<PasswordChangedRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PasswordChangedRequirement requirement)
    {
        if (context.User.FindFirst(HmsClaims.MustChangePassword)?.Value == "true")
        {
            context.Fail(new AuthorizationFailureReason(this, "password_change_required"));
        }
        else
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
