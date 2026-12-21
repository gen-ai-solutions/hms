using System.Text.RegularExpressions;
using Hms.Domain.Common;

namespace Hms.Domain.Patients;

/// <summary>Pakistani CNIC: 13 digits, usually written 12345-1234567-1.</summary>
public static partial class NationalId
{
    /// <summary>Returns the 13 digits, or throws for anything else.</summary>
    public static string NormalizeCnic(string input)
    {
        var digits = NonDigits().Replace(input ?? string.Empty, string.Empty);
        if (digits.Length != 13 || !Allowed().IsMatch(input!.Trim()))
        {
            throw new ValidationException("nationalId", "Enter the 13-digit CNIC, for example 42101-1234567-1.");
        }

        return digits;
    }

    [GeneratedRegex(@"\D")]
    private static partial Regex NonDigits();

    [GeneratedRegex(@"^\d{5}-?\d{7}-?\d$")]
    private static partial Regex Allowed();
}
