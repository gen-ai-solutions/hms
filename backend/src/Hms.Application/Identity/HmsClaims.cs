namespace Hms.Application.Identity;

/// <summary>Claim names written into the session cookie.</summary>
public static class HmsClaims
{
    public const string UserId = "sub";
    public const string Role = "role";
    public const string HospitalId = "hospital_id";
    public const string FullName = "name";
    public const string SessionId = "sid";
    public const string MustChangePassword = "must_change_password";
}
