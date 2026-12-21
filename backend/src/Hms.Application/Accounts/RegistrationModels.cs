using Hms.Domain.Patients;

namespace Hms.Application.Accounts;

/// <summary>Patient sign-up. Creates the login and the patient's own record together.</summary>
public sealed record RegisterPatientRequest(
    string FullName,
    string Phone,
    string Password,
    DateOnly? DateOfBirth,
    Sex? Sex,
    string? Email);

public sealed record ForgotPasswordRequest(string Phone);

public sealed record ResetPasswordRequest(string Phone, string Code, string NewPassword);
