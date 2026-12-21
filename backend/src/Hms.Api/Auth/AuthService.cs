using System.Security.Claims;
using Hms.Api.Errors;
using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Domain.Audit;
using Hms.Domain.Common;
using Hms.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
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
    IAuditLog audit,
    IDataProtectionProvider protection,
    TimeProvider clock)
{
    public const string Scheme = "hms";

    /// <summary>How long the second step may take after a correct password.</summary>
    public static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(5);

    private const string _challengePurpose = "hms.two-step-login.v1";
    private const string _tokenProvider = "[HmsTwoStep]";
    private const string _lastCodeToken = "LastCode";

    /// <summary>
    /// Checks the password. Without two-step login that starts the session; with it, the
    /// answer is a challenge and nothing is signed in until <see cref="CompleteTwoStepAsync"/>.
    /// </summary>
    public async Task<LoginResult> LoginAsync(HttpContext http, LoginRequest request, CancellationToken ct)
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

        if (!result.Succeeded)
        {
            // Recorded against the account (not the anonymous caller), so management can
            // see someone trying to guess a colleague's password.
            await audit.RecordAsync(AuditAction.LoginFailed, "User", user.Id.ToString(),
                new { lockedOut = result.IsLockedOut }, ct);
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

        if (user.TwoFactorEnabled)
        {
            return new LoginResult(null, Challenge(user));
        }

        return new LoginResult(await StartSessionAsync(http, user, twoStep: null, ct), null);
    }

    /// <summary>
    /// The second step: a 6-digit code from the authenticator app, or one of the recovery
    /// codes. Wrong codes count toward the same lockout as wrong passwords.
    /// </summary>
    public async Task<MeResponse> CompleteTwoStepAsync(HttpContext http, TwoStepLoginRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await UserFromChallengeAsync(request.Challenge);
        if (await users.IsLockedOutAsync(user))
        {
            throw new ForbiddenException("locked_out",
                "Too many wrong codes. For your safety this account is locked for 15 minutes.");
        }

        var code = NormalizeCode(request.Code);
        var method = await CheckCodeAsync(user, code);
        if (method is null)
        {
            await users.AccessFailedAsync(user);
            await audit.RecordAsync(AuditAction.LoginFailed, "User", user.Id.ToString(),
                new { step = "two-step", lockedOut = await users.IsLockedOutAsync(user) }, ct);
            throw new UnauthorizedException("invalid_code", "That code is not right. Check the time on your phone and try the newest code.");
        }

        await users.ResetAccessFailedCountAsync(user);
        if (!user.IsActive)
        {
            throw new ForbiddenException("account_disabled",
                "This account has been disabled. Contact your hospital's management.");
        }

        return await StartSessionAsync(http, user, method, ct);
    }

    public async Task<TwoStepStatus> TwoStepStatusAsync(ClaimsPrincipal principal)
    {
        var user = await FindSignedInAsync(principal);
        return new TwoStepStatus(user.TwoFactorEnabled, user.TwoFactorEnabled ? await users.CountRecoveryCodesAsync(user) : 0);
    }

    /// <summary>A new secret for the authenticator app. Two-step login stays off until a code from it is confirmed.</summary>
    public async Task<TwoStepSetup> StartTwoStepSetupAsync(ClaimsPrincipal principal)
    {
        var user = await FindSignedInAsync(principal);
        if (user.TwoFactorEnabled)
        {
            throw new ConflictException("two_step_already_on", "Two-step login is already on. Turn it off first to use a new phone.");
        }

        IdentityErrors.ThrowIfFailed(await users.ResetAuthenticatorKeyAsync(user));
        var key = await users.GetAuthenticatorKeyAsync(user) ?? throw new InvalidOperationException("No authenticator key.");
        var issuer = tenant.Hospital is { } h ? $"HMS {h.Name}" : "HMS Platform";
        var account = user.PhoneNumber ?? user.UserName ?? "account";
        var uri = $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}" +
            $"?secret={key}&issuer={Uri.EscapeDataString(issuer)}&digits=6&period=30";
        return new TwoStepSetup(FormatKey(key), uri);
    }

    /// <summary>Turns two-step login on once the person proves their app works. Other devices are logged out.</summary>
    public async Task<RecoveryCodes> EnableTwoStepAsync(HttpContext http, TwoStepCodeRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await FindSignedInAsync(http.User);
        if (user.TwoFactorEnabled)
        {
            throw new ConflictException("two_step_already_on", "Two-step login is already on.");
        }

        var code = NormalizeCode(request.Code);
        if (code.Length != 6 || !await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code))
        {
            throw new ValidationException("code", "That code is not right. Enter the 6-digit code your app shows now.");
        }

        IdentityErrors.ThrowIfFailed(await users.SetTwoFactorEnabledAsync(user, true));
        await RememberCodeAsync(user, code);
        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10) ?? [];
        await audit.RecordAsync(AuditAction.TwoStepEnabled, "User", user.Id.ToString(), ct: ct);
        await sessions.EndAllForUserAsync(user.Id, "two_step_enabled", exceptSessionId: CurrentSessionId(http), ct);
        return new RecoveryCodes([.. codes.Select(FormatRecoveryCode)]);
    }

    public async Task DisableTwoStepAsync(ClaimsPrincipal principal, PasswordConfirmation request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await FindSignedInAsync(principal);
        await ConfirmPasswordAsync(user, request.Password);
        if (!user.TwoFactorEnabled)
        {
            return;
        }

        IdentityErrors.ThrowIfFailed(await users.SetTwoFactorEnabledAsync(user, false));
        IdentityErrors.ThrowIfFailed(await users.ResetAuthenticatorKeyAsync(user));
        await audit.RecordAsync(AuditAction.TwoStepDisabled, "User", user.Id.ToString(), new { method = "self" }, ct);
    }

    public async Task<RecoveryCodes> RenewRecoveryCodesAsync(ClaimsPrincipal principal, PasswordConfirmation request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await FindSignedInAsync(principal);
        await ConfirmPasswordAsync(user, request.Password);
        if (!user.TwoFactorEnabled)
        {
            throw new BusinessRuleException("two_step_off", "Turn on two-step login first.");
        }

        var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10) ?? [];
        await audit.RecordAsync(AuditAction.RecoveryCodesRenewed, "User", user.Id.ToString(), ct: ct);
        return new RecoveryCodes([.. codes.Select(FormatRecoveryCode)]);
    }

    private async Task<MeResponse> StartSessionAsync(HttpContext http, ApplicationUser user, string? twoStep, CancellationToken ct)
    {
        // A direct update: no concurrency stamp involved, so parallel logins never clash on it.
        var now = clock.GetUtcNow();
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.LastLoginAt, now), ct);

        var session = await sessions.StartAsync(user, http.Connection.RemoteIpAddress?.ToString(),
            http.Request.Headers.UserAgent.ToString(), ct);
        await IssueCookieAsync(http, user, session.Id, session.ExpiresAt);
        await audit.RecordAsync(AuditAction.Login, "User", user.Id.ToString(), new { sessionId = session.Id, twoStep }, ct);
        return await MeAsync(user, ct);
    }

    /// <summary>
    /// The challenge is the user id, the hospital and the account's security stamp, encrypted
    /// and signed by ASP.NET Data Protection with a 5-minute expiry. It needs no table, cannot be
    /// forged or read, and stops working when the password or two-step settings change
    /// (both change the security stamp) or when used at another hospital.
    /// </summary>
    private TwoStepChallenge Challenge(ApplicationUser user)
    {
        var expires = clock.GetUtcNow().Add(ChallengeLifetime);
        var payload = string.Join('|', user.Id, tenant.HospitalId?.ToString() ?? "platform", user.SecurityStamp);
        var token = protection.CreateProtector(_challengePurpose).ToTimeLimitedDataProtector().Protect(payload, expires);
        return new TwoStepChallenge(token, expires);
    }

    private async Task<ApplicationUser> UserFromChallengeAsync(string? challenge)
    {
        string payload;
        try
        {
            payload = protection.CreateProtector(_challengePurpose).ToTimeLimitedDataProtector()
                .Unprotect(challenge ?? string.Empty, out var expires);
            if (expires < clock.GetUtcNow()) throw new System.Security.Cryptography.CryptographicException("Expired.");
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            throw ChallengeExpired();
        }

        var parts = payload.Split('|');
        if (parts.Length != 3 || parts[1] != (tenant.HospitalId?.ToString() ?? "platform"))
        {
            throw ChallengeExpired();
        }

        var user = await users.FindByIdAsync(parts[0]);
        return user is null || user.SecurityStamp != parts[2] || !user.TwoFactorEnabled ? throw ChallengeExpired() : user;
    }

    /// <summary>Returns how the code was accepted ("app" or "recovery"), or null when it was not.</summary>
    private async Task<string?> CheckCodeAsync(ApplicationUser user, string code)
    {
        if (code.Length == 6 && code.All(char.IsAsciiDigit))
        {
            // Identity accepts a code for a short while either side of now, so the same code
            // could be replayed by someone who saw it. The last accepted code is kept and refused.
            var last = await users.GetAuthenticationTokenAsync(user, _tokenProvider, _lastCodeToken);
            if (last == code || !await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code))
            {
                return null;
            }

            await RememberCodeAsync(user, code);
            return "app";
        }

        // Identity stores recovery codes as "XXXXX-XXXXX" and compares them exactly.
        var recovery = code.ToUpperInvariant();
        if (recovery.Length != 10)
        {
            return null;
        }

        return (await users.RedeemTwoFactorRecoveryCodeAsync(user, $"{recovery[..5]}-{recovery[5..]}")).Succeeded ? "recovery" : null;
    }

    private async Task RememberCodeAsync(ApplicationUser user, string code) =>
        IdentityErrors.ThrowIfFailed(await users.SetAuthenticationTokenAsync(user, _tokenProvider, _lastCodeToken, code));

    private async Task ConfirmPasswordAsync(ApplicationUser user, string? password)
    {
        if (!await users.CheckPasswordAsync(user, password ?? string.Empty))
        {
            throw new ValidationException("password", "That is not your current password.");
        }
    }

    /// <summary>Spaces and dashes are ignored, so "123 456" and recovery codes typed with dashes both work.</summary>
    internal static string NormalizeCode(string? code) =>
        new([.. (code ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c != '-').Select(char.ToLowerInvariant)]);

    /// <summary>Groups the key in fours ("abcd efgh …") so it is easier to type into an app.</summary>
    internal static string FormatKey(string key) =>
        string.Join(' ', key.ToLowerInvariant().Chunk(4).Select(c => new string(c)));

    /// <summary>Identity's codes already read "XXXXX-XXXXX"; any other shape is grouped the same way.</summary>
    internal static string FormatRecoveryCode(string code) =>
        code.Length == 10 && !code.Contains('-', StringComparison.Ordinal) ? $"{code[..5]}-{code[5..]}" : code;

    private static Guid CurrentSessionId(HttpContext http) => Guid.Parse(http.User.FindFirstValue(HmsClaims.SessionId)!);

    private static UnauthorizedException ChallengeExpired() =>
        new("two_step_expired", "This login has expired. Enter your phone number and password again.");

    public async Task LogoutAsync(HttpContext http, CancellationToken ct)
    {
        if (Guid.TryParse(http.User.FindFirstValue(HmsClaims.SessionId), out var sessionId))
        {
            await sessions.EndAsync(sessionId, "logout", ct);
            if (Guid.TryParse(http.User.FindFirstValue(HmsClaims.UserId), out var userId))
            {
                await audit.RecordAsync(AuditAction.Logout, "User", userId.ToString(), ct: ct);
            }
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
            throw IdentityErrors.ToValidation(result, "newPassword", wrongCurrentField: "currentPassword");
        }

        user.MustChangePassword = false;
        await users.UpdateAsync(user);
        await audit.RecordAsync(AuditAction.PasswordChanged, "User", user.Id.ToString(), ct: ct);

        // Everyone else holding this account is logged out; this session continues.
        var sessionId = Guid.Parse(http.User.FindFirstValue(HmsClaims.SessionId)!);
        await sessions.EndAllForUserAsync(user.Id, "password_changed", exceptSessionId: sessionId, ct);
        var expires = (await http.AuthenticateAsync(Scheme)).Properties?.ExpiresUtc ?? clock.GetUtcNow().AddHours(1);
        await IssueCookieAsync(http, user, sessionId, expires);
        return await MeAsync(user, ct);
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
            user.Role, hospital, user.MustChangePassword, user.TwoFactorEnabled));
    }

    private static UnauthorizedException InvalidCredentials() => new UnauthorizedException("invalid_credentials", "Wrong phone number or password.");
}
