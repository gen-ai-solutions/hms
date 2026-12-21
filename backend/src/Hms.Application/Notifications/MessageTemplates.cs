using System.Globalization;
using Hms.Domain.Notifications;

namespace Hms.Application.Notifications;

/// <summary>The facts a message about an appointment needs, already in the hospital's local time.</summary>
public sealed record AppointmentFacts(
    string HospitalName, string? HospitalPhone, string PatientName, string DoctorName, string DepartmentName, DateTimeOffset LocalStart, string? HospitalSlug);

/// <summary>
/// The words of every message, in one place. English for now; each template is chosen by
/// kind, so an Urdu set can be added beside it without touching the code that sends them.
/// Messages hold the time, the doctor and the hospital, never clinical details, because a
/// text or email can be read by whoever holds the phone.
/// </summary>
public static class MessageTemplates
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB");

    private static string When(DateTimeOffset local) =>
        local.ToString("dddd d MMMM yyyy 'at' h:mm tt", En);

    private static string Contact(AppointmentFacts f) =>
        f.HospitalPhone is { Length: > 0 } phone ? $" To change it, call {f.HospitalName} on {phone}." : string.Empty;

    public static (string Subject, string Body) Appointment(NotificationKind kind, AppointmentFacts f) => kind switch
    {
        NotificationKind.BookingConfirmed => (
            $"Appointment booked: {f.DoctorName}, {When(f.LocalStart)}",
            $"Dear {f.PatientName}, your appointment with {f.DoctorName} ({f.DepartmentName}) at {f.HospitalName} is booked for {When(f.LocalStart)}. "
            + $"Please arrive 10 minutes early and pay the fee at the desk.{Contact(f)}"),
        NotificationKind.AppointmentMoved => (
            $"Appointment moved: {f.DoctorName}, {When(f.LocalStart)}",
            $"Dear {f.PatientName}, your appointment with {f.DoctorName} at {f.HospitalName} has been moved to {When(f.LocalStart)}.{Contact(f)}"),
        NotificationKind.AppointmentCancelled => (
            $"Appointment cancelled: {f.DoctorName}, {When(f.LocalStart)}",
            $"Dear {f.PatientName}, your appointment with {f.DoctorName} at {f.HospitalName} on {When(f.LocalStart)} has been cancelled. "
            + "You can book another time online or at the desk."),
        NotificationKind.Reminder24Hours or NotificationKind.Reminder2Hours => (
            $"Reminder: {f.DoctorName}, {When(f.LocalStart)}",
            $"Dear {f.PatientName}, this is a reminder of your appointment with {f.DoctorName} at {f.HospitalName} on {When(f.LocalStart)}. "
            + $"Please arrive 10 minutes early.{Contact(f)}"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not an appointment message."),
    };

    public static (string Subject, string Body) VisitSummaryReady(string hospitalName, string patientName, string doctorName) => (
        $"Your visit summary from {hospitalName}",
        $"Dear {patientName}, {doctorName} has finished your visit record. Log in to {hospitalName} on HMS and open My visits to read it and your prescription.");

    public static (string Subject, string Body) FollowUpDue(string hospitalName, string patientName, string doctorName, DateOnly due) => (
        $"Time to book your follow-up with {doctorName}",
        $"Dear {patientName}, {doctorName} asked to see you again around {due.ToString("d MMMM yyyy", En)}. "
        + $"Please book your follow-up at {hospitalName} online or at the desk.");

    public static (string Subject, string Body) PasswordResetCode(string hospitalName, string code, TimeSpan validFor) => (
        $"{hospitalName}: password reset code",
        $"Your {hospitalName} password reset code is {code}. It works for {(int)validFor.TotalMinutes} minutes. If you did not ask for it, ignore this message.");
}
