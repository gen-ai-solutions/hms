using Hms.Api.Security;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Hms.Api.Auth;

/// <summary>Login and two-step login routes, the same in the platform area and in every hospital.</summary>
internal static class AuthEndpoints
{
    public static void MapLogin(RouteGroupBuilder auth, string namePrefix)
    {
        auth.MapPost("/login", async Task<Results<Ok<MeResponse>, Ok<TwoStepChallenge>>> (LoginRequest request, AuthService service, HttpContext http, CancellationToken ct) =>
            {
                var result = await service.LoginAsync(http, request, ct);
                return result.TwoStep is { } challenge ? TypedResults.Ok(challenge) : TypedResults.Ok(result.Me!);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimits.Auth)
            .WithName($"{namePrefix}Login")
            .WithDescription("Answers the signed-in user, or { twoStepRequired, challenge, expiresAt } when the account uses two-step login.");
        auth.MapPost("/login/two-step", async (TwoStepLoginRequest request, AuthService service, HttpContext http, CancellationToken ct) =>
                TypedResults.Ok(await service.CompleteTwoStepAsync(http, request, ct)))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimits.Auth)
            .WithName($"{namePrefix}LoginTwoStep")
            .WithSummary("Finish logging in with the code from the authenticator app, or a recovery code");
    }

    public static void MapTwoStep(RouteGroupBuilder auth, string namePrefix)
    {
        var twoStep = auth.MapGroup("/two-step").RequireAuthorization(Policies.SignedIn);
        twoStep.MapGet("/", (AuthService service, HttpContext http) => service.TwoStepStatusAsync(http.User))
            .WithName($"{namePrefix}TwoStepStatus");
        twoStep.MapPost("/setup", (AuthService service, HttpContext http) => service.StartTwoStepSetupAsync(http.User))
            .WithName($"{namePrefix}TwoStepSetup")
            .WithSummary("A new secret for the authenticator app (two-step login stays off until confirmed)");
        twoStep.MapPost("/enable", (TwoStepCodeRequest request, AuthService service, HttpContext http, CancellationToken ct) =>
                service.EnableTwoStepAsync(http, request, ct))
            .WithName($"{namePrefix}TwoStepEnable")
            .WithDescription("Confirms a code from the app, turns two-step login on, logs out other devices, and answers 10 recovery codes (shown once).");
        twoStep.MapPost("/disable", async (PasswordConfirmation request, AuthService service, HttpContext http, CancellationToken ct) =>
            {
                await service.DisableTwoStepAsync(http.User, request, ct);
                return TypedResults.NoContent();
            })
            .WithName($"{namePrefix}TwoStepDisable");
        twoStep.MapPost("/recovery-codes", (PasswordConfirmation request, AuthService service, HttpContext http, CancellationToken ct) =>
                service.RenewRecoveryCodesAsync(http.User, request, ct))
            .WithName($"{namePrefix}TwoStepRecoveryCodes")
            .WithSummary("New recovery codes; the old ones stop working");
    }
}
