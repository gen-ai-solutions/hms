using System.Text.RegularExpressions;

namespace Hms.Domain.Common;

/// <summary>
/// A phone number in international E.164 form (for example <c>+923001234567</c>).
/// Phone numbers are the login for every user, so they must compare reliably however
/// they were typed.
/// </summary>
/// <remarks>
/// Accepted input (Pakistan is the default country):
/// <list type="bullet">
/// <item><c>0300 1234567</c>, <c>0300-1234567</c> (national, leading 0)</item>
/// <item><c>3001234567</c> (national, no leading 0)</item>
/// <item><c>923001234567</c>, <c>+923001234567</c>, <c>00923001234567</c></item>
/// <item>Any other country in <c>+</c> or <c>00</c> form, 8 to 15 digits</item>
/// </list>
/// Spaces, dashes, dots and brackets are ignored.
/// </remarks>
public sealed partial record PhoneNumber
{
    private PhoneNumber(string value) => Value = value;

    /// <summary>E.164 form, always starting with <c>+</c>.</summary>
    public string Value { get; }

    /// <summary>True for a Pakistani mobile number (+92 3xx xxxxxxx).</summary>
    public bool IsPakistaniMobile => PakistaniMobile().IsMatch(Value);

    public static bool TryParse(string? input, out PhoneNumber? phone)
    {
        phone = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var raw = input.Trim();
        var hasPlus = raw.StartsWith('+');
        var digits = NonDigits().Replace(raw, string.Empty);
        if (digits.Length == 0 || NonDigitsAllowed().IsMatch(raw))
        {
            return false;
        }

        string e164;
        if (hasPlus)
        {
            e164 = "+" + digits;
        }
        else if (digits.StartsWith("00", StringComparison.Ordinal))
        {
            e164 = "+" + digits[2..];
        }
        else if (digits.Length == 11 && digits[0] == '0')
        {
            e164 = "+92" + digits[1..];
        }
        else if (digits.Length == 12 && digits.StartsWith("92", StringComparison.Ordinal))
        {
            e164 = "+" + digits;
        }
        else if (digits.Length == 10 && digits[0] == '3')
        {
            e164 = "+92" + digits;
        }
        else
        {
            return false;
        }

        if (!E164().IsMatch(e164))
        {
            return false;
        }

        // A Pakistani number must have the right length for its country code.
        if (e164.StartsWith("+92", StringComparison.Ordinal) && e164.Length is < 12 or > 13)
        {
            return false;
        }

        phone = new PhoneNumber(e164);
        return true;
    }

    /// <summary>Parses or throws a <see cref="ValidationException"/> for <paramref name="field"/>.</summary>
    public static PhoneNumber Parse(string? input, string field = "phone") =>
        TryParse(input, out var phone)
            ? phone!
            : throw new ValidationException(field, "Enter a valid phone number, for example 0300 1234567.");

    /// <summary>Parses a number that will be used to log in: Pakistani numbers must be mobiles.</summary>
    public static PhoneNumber ParseMobile(string? input, string field = "phone")
    {
        var phone = Parse(input, field);
        if (phone.Value.StartsWith("+92", StringComparison.Ordinal) && !phone.IsPakistaniMobile)
        {
            throw new ValidationException(field, "Enter a mobile number, for example 0300 1234567.");
        }

        return phone;
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"[^\d]")]
    private static partial Regex NonDigits();

    // Anything other than digits, +, spaces, dashes, dots and brackets makes the input invalid.
    [GeneratedRegex(@"[^\d+\s\-\.\(\)]")]
    private static partial Regex NonDigitsAllowed();

    [GeneratedRegex(@"^\+[1-9]\d{7,14}$")]
    private static partial Regex E164();

    [GeneratedRegex(@"^\+923\d{9}$")]
    private static partial Regex PakistaniMobile();
}
