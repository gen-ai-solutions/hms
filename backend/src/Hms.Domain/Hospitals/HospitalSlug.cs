using System.Text.RegularExpressions;
using Hms.Domain.Common;

namespace Hms.Domain.Hospitals;

/// <summary>
/// A hospital's short address name, used in its web address
/// (<c>city-hospital.hms.example</c>, or <c>/city-hospital</c> on one domain).
/// </summary>
/// <remarks>
/// Rules: 3 to 40 characters; lowercase letters, digits and single hyphens; starts and
/// ends with a letter or digit. Some names are reserved because the platform uses them.
/// </remarks>
public static partial class HospitalSlug
{
    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
    {
        "www", "api", "app", "admin", "platform", "health", "static", "assets", "login", "logout",
        "register", "signup", "help", "support", "status", "docs", "mail", "email", "hms", "system",
        "root", "test", "demo-admin", "_next", "favicon", "robots",
    };

    public static string Normalize(string? input) => (input ?? string.Empty).Trim().ToLowerInvariant();

    public static string Validate(string? input, string field = "slug")
    {
        var slug = Normalize(input);
        if (!Pattern().IsMatch(slug) || slug.Contains("--", StringComparison.Ordinal))
        {
            throw new ValidationException(field,
                "Use 3 to 40 lowercase letters, digits or single hyphens, starting and ending with a letter or digit.");
        }

        if (Reserved.Contains(slug))
        {
            throw new ValidationException(field, $"'{slug}' is reserved by the platform. Choose another name.");
        }

        return slug;
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{1,38}[a-z0-9]$")]
    private static partial Regex Pattern();
}
