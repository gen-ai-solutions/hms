using Hms.Domain.Identity;

namespace Hms.Api.Auth;

public sealed record LoginRequest(string Phone, string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record HospitalRef(Guid Id, string Slug, string Name);

/// <summary>The signed-in user, as the screens need it.</summary>
public sealed record MeResponse(
    Guid Id,
    string FullName,
    string Phone,
    string? Email,
    UserRole Role,
    HospitalRef? Hospital,
    bool MustChangePassword,
    bool TwoStepEnabled);

/// <summary>
/// The answer to a correct password on an account with two-step login: no session yet,
/// only a short-lived challenge to send back with the code from the authenticator app.
/// </summary>
public sealed record TwoStepChallenge(string Challenge, DateTimeOffset ExpiresAt)
{
    public bool TwoStepRequired => true;
}

/// <summary>Either the signed-in user, or a request for the second step.</summary>
public sealed record LoginResult(MeResponse? Me, TwoStepChallenge? TwoStep);

public sealed record TwoStepLoginRequest(string Challenge, string Code);

public sealed record TwoStepStatus(bool Enabled, int RecoveryCodesLeft);

/// <summary>The secret for the authenticator app, as a key to type and as a link a QR code can carry.</summary>
public sealed record TwoStepSetup(string SharedKey, string AuthenticatorUri);

public sealed record TwoStepCodeRequest(string Code);

public sealed record PasswordConfirmation(string Password);

/// <summary>Shown once. Each code signs in once, for when the phone with the app is lost.</summary>
public sealed record RecoveryCodes(IReadOnlyList<string> Codes);
