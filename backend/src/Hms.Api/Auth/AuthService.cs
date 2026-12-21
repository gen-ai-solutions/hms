using System.Security.Claims;
using Hms.Api.Errors;
using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Domain.Common;
using Hms.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Auth;

/// <summary>
/// Login, logout and password change, shared by the platform area and every hospital.
/// The caller has already set the tenant scope; the user lookup only sees users in it.
/// </summary>
internal sealed class AuthService(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    ISessionService sessions,
    ITenantContext tenant,
    IHmsDbContext db,
    TimeProvider clock)
{
    public const string Scheme = "hms";

    public async Task<MeResponse> LoginAsync(HttpContext http, LoginRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!PhoneNumber.TryParse(request.Phone, out var phone) || string.IsNullOrEmpty(request.Password))
        {
            throw InvalidCredentials();
        }

        var userName = ApplicationUser.UserNameFor(tenant.HospitalId, phone!);
        var user = await users.FindByNameAsync(userName);
        if (user is null)
        {
            // Hash anyway, so "no such account" takes as long as "wrong password"
            // and response times cannot be used to discover registered numbers.
            users.PasswordHasher.HashPassword(new ApplicationUser(), request.Password);
            throw InvalidCredentials();
        }

        // Identity updates the user row (failed-attempt counter) with an optimistic
        // concurrency check. Two logins at the same moment (two devices, a double click)
        // can collide; reload and try again rather than failing the person.
        SignInResult result;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
                break;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 3)
            {
                user = await users.FindByNameAsync(userName) ?? throw InvalidCredentials();
            }
        }

        if (result.IsLockedOut)
        {
            throw new ForbiddenException("locked_out",
                "Too many wrong passwords. For your safety this account is locked for 15 minutes.");
        }

        if (!result.Succeeded)
        {
            throw InvalidCredentials();
        }

        // Checked only after the right password, so it reveals nothing to someone guessing.
        if (!user.IsActive)
        {
            throw new ForbiddenException("account_disabled",
                "This account has been disabled. Contact your hospital's management.");
        }

        // A direct update: no concurrency stamp involved, so parallel logins never clash on it.
        var now = clock.GetUtcNow();
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.LastLoginAt, now), ct);

        var session = await sessions.StartAsync(user, http.Connection.RemoteIpAddress?.ToString(),
            http.Request.Headers.UserAgent.ToString(), ct);
        await IssueCookieAsync(http, user, session.Id, session.ExpiresAt);
        return await MeAsync(user, ct);
    }

    public async Task LogoutAsync(HttpContext http, CancellationToken ct)
    {
        if (Guid.TryParse(http.User.FindFirstValue(HmsClaims.SessionId), out var sessionId))
        {
            await sessions.EndAsync(sessionId, "logout", ct);
        }

        await http.SignOutAsync(Scheme);
    }

    public async Task<MeResponse> GetMeAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var user = await FindSignedInAsync(principal);
        return await MeAsync(user, ct);
    }

    public async Task<MeResponse> ChangePasswordAsync(HttpContext http, ChangePasswordRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await FindSignedInAsync(http.User);
        if (request.CurrentPassword == request.NewPassword)
        {
            throw new ValidationException("newPassword", "Choose a password different from the current one.");
        }

        var result = await users.ChangePasswordAsync(user, request.CurrentPassword ?? string.Empty, request.NewPassword ?? string.Empty);
        if (!result.Succeeded)
        {
            throw ToValidation(result, "newPassword", wrongCurrentField: "currentPassword");
        }

        user.MustChangePassword = false;
        await users.UpdateAsync(user);

        // Everyone else holding this account is logged out; this session continues.
        var sessionId = Guid.Parse(http.User.FindFirstValue(HmsClaims.SessionId)!);
        await sessions.EndAllForUserAsync(user.Id, "password_changed", exceptSessionId: sessionId, ct);
        var expires = (await http.AuthenticateAsync(Scheme)).Properties?.ExpiresUtc ?? clock.GetUtcNow().AddHours(1);
        await IssueCookieAsync(http, user, sessionId, expires);
        return await MeAsync(user, ct);
    }

    /// <summary>Turns Identity's password errors into field errors the screens can show.</summary>
    public static ValidationException ToValidation(IdentityResult result, string field, string? wrongCurrentField = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        var errors = new Dictionary<string, List<string>>();
        foreach (var error in result.Errors)
        {
            var key = error.Code == "PasswordMismatch" && wrongCurrentField is not null ? wrongCurrentField : field;
            var message = error.Code switch
            {
                "PasswordMismatch" => "The current password is not correct.",
                "PasswordTooShort" => "Use at least 8 characters.",
                "PasswordRequiresUniqueChars" => "Use a mix of at least 3 different characters.",
                _ => error.Description,
            };
            if (!errors.TryGetValue(key, out var list))
            {
                errors[key] = list = [];
            }

            list.Add(message);
        }

        return new ValidationException(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
    }

    private async Task<ApplicationUser> FindSignedInAsync(ClaimsPrincipal principal) =>
        await users.FindByIdAsync(principal.FindFirstValue(HmsClaims.UserId) ?? string.Empty)
        ?? throw new NotFoundException("Account");

    private static async Task IssueCookieAsync(HttpContext http, ApplicationUser user, Guid sessionId, DateTimeOffset expiresAt)
    {
        var claims = new List<Claim>
        {
            new(HmsClaims.UserId, user.Id.ToString()),
            new(HmsClaims.Role, user.Role.ToString()),
            new(HmsClaims.FullName, user.FullName),
            new(HmsClaims.SessionId, sessionId.ToString()),
            new(HmsClaims.MustChangePassword, user.MustChangePassword ? "true" : "false"),
        };
        if (user.HospitalId is { } hospitalId)
        {
            claims.Add(new Claim(HmsClaims.HospitalId, hospitalId.ToString()));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme, HmsClaims.FullName, HmsClaims.Role));
        await http.SignInAsync(Scheme, principal, new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = expiresAt,
            AllowRefresh = false,
        });
    }

    private Task<MeResponse> MeAsync(ApplicationUser user, CancellationToken ct)
    {
        _ = ct;
        var hospital = tenant.Hospital is { } h ? new HospitalRef(h.Id, h.Slug, h.Name) : null;
        return Task.FromResult(new MeResponse(user.Id, user.FullName, user.PhoneNumber ?? string.Empty, user.Email,
            user.Role, hospital, user.MustChangePassword));
    }

    private static UnauthorizedException InvalidCredentials() => new UnauthorizedException("invalid_credentials", "Wrong phone number or password.");
}
