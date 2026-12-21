using Hms.Domain.Common;
using Microsoft.AspNetCore.Identity;

namespace Hms.Application.Identity;

public static class IdentityErrors
{
    /// <summary>Turns Identity's errors into field errors the screens can show.</summary>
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
                "DuplicateUserName" => "An account with this phone number already exists at this hospital.",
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

    /// <summary>Throws the right exception for a failed Identity operation.</summary>
    public static void ThrowIfFailed(IdentityResult result, string field = "password")
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Succeeded)
        {
            return;
        }

        if (result.Errors.Any(e => e.Code == "DuplicateUserName"))
        {
            throw new ConflictException("phone_registered",
                "An account with this phone number already exists at this hospital. Log in, or reset your password.");
        }

        throw ToValidation(result, field);
    }
}
