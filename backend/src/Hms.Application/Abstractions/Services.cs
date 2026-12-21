namespace Hms.Application.Abstractions;

/// <summary>Ends server-side sessions (implemented with the session store in Infrastructure).</summary>
public interface ISessionRevoker
{
    Task EndAllForUserAsync(Guid userId, string reason, Guid? exceptSessionId = null, CancellationToken ct = default);
}

/// <summary>Per-hospital running numbers (medical record numbers, later token numbers).
/// Safe under concurrency: two requests never get the same number.</summary>
public interface IHospitalCounters
{
    Task<long> NextAsync(string counter, CancellationToken ct = default);
}

/// <summary>Encrypts and decrypts national identity numbers.</summary>
public interface INationalIdProtector
{
    string Protect(string plain);

    string Unprotect(string encrypted);
}

/// <summary>Makes readable temporary passwords for accounts created by staff.</summary>
public interface ITemporaryPasswordGenerator
{
    string Generate();
}

/// <summary>Delivers a password reset code to the account holder (email or text, Stage 7).</summary>
public interface IPasswordResetNotifier
{
    Task SendAsync(Identity.ApplicationUser user, string code, TimeSpan validFor, CancellationToken ct = default);
}
