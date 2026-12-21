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

    public static void Register(AuthorizationOptions options)
    {
        options.AddPolicy(SignedIn, p => p.RequireAuthenticatedUser());
        options.AddPolicy(PlatformOwner, p => Role(p, UserRole.PlatformOwner));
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
