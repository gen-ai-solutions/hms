using Hms.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Hms.Api.Security;

/// <summary>
/// Answers failed authorization with problem details instead of a redirect or an empty
/// body: 401 when nobody is signed in, 403 otherwise, with a specific code when the user
/// must first change a temporary password.
/// </summary>
internal sealed class ProblemAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(authorizeResult);
        if (authorizeResult.Challenged)
        {
            await Problems.WriteAsync(context, StatusCodes.Status401Unauthorized, "not_authenticated",
                "Please log in to continue.");
            return;
        }

        if (authorizeResult.Forbidden)
        {
            var mustChange = authorizeResult.AuthorizationFailure?.FailureReasons
                .Any(r => r.Message == "password_change_required") == true;
            if (mustChange)
            {
                await Problems.WriteAsync(context, StatusCodes.Status403Forbidden, "password_change_required",
                    "Choose a new password before continuing.");
            }
            else
            {
                await Problems.WriteAsync(context, StatusCodes.Status403Forbidden, "forbidden",
                    "You do not have permission to do this.");
            }

            return;
        }

        await _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
