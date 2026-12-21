using Hms.Application.Identity;
using Microsoft.AspNetCore.Identity;

namespace Hms.Infrastructure.Identity;

/// <summary>
/// Refuses passwords that are easy to guess. Following current guidance (NIST SP 800-63B),
/// we require length (8+) and block known-bad choices instead of forcing symbols and
/// capitals, which mostly produce passwords like "Password1!".
/// </summary>
internal sealed class CommonPasswordValidator : IPasswordValidator<ApplicationUser>
{
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "password1", "password12", "password123", "passw0rd", "12345678", "123456789", "1234567890",
        "11111111", "00000000", "87654321", "qwerty123", "qwertyui", "abcd1234", "abc12345", "iloveyou",
        "welcome1", "welcome123", "letmein1", "admin123", "administrator", "pakistan", "pakistan1",
        "pakistan123", "karachi1", "lahore123", "islamabad", "hospital", "hospital1", "doctor123",
        "patient1", "changeme", "default1", "zaq12wsx", "1q2w3e4r", "asdfghjk", "superman",
    };

    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (string.IsNullOrEmpty(password))
        {
            return Task.FromResult(IdentityResult.Success); // length rule reports this
        }

        var errors = new List<IdentityError>();
        if (Common.Contains(password) || password.Distinct().Count() <= 2)
        {
            errors.Add(new IdentityError { Code = "PasswordTooCommon", Description = "This password is too easy to guess. Choose another." });
        }

        // The phone number is the login, so it must not also be the password.
        var phoneDigits = new string((user.PhoneNumber ?? string.Empty).Where(char.IsDigit).ToArray());
        if (phoneDigits.Length >= 7 && password.Contains(phoneDigits[^7..], StringComparison.Ordinal))
        {
            errors.Add(new IdentityError { Code = "PasswordContainsPhone", Description = "Your password must not contain your phone number." });
        }

        return Task.FromResult(errors.Count == 0 ? IdentityResult.Success : IdentityResult.Failed([.. errors]));
    }
}
