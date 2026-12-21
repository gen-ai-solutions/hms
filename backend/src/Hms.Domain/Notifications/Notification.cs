using Hms.Domain.Common;

namespace Hms.Domain.Notifications;

public enum MessageChannel
{
    Email,
    Sms,
}

public enum NotificationKind
{
    BookingConfirmed,
    AppointmentMoved,
    AppointmentCancelled,
    Reminder24Hours,
    Reminder2Hours,
    FollowUpDue,
    VisitSummaryReady,
    PasswordResetCode,
    OnlineAccessGiven,
}

public enum NotificationStatus
{
    /// <summary>Waiting for its time, or for a retry.</summary>
    Pending,

    Sent,

    /// <summary>Gave up after the last retry; staff can send it again.</summary>
    Failed,

    /// <summary>No longer needed (the appointment was cancelled, moved or the patient arrived).</summary>
    Cancelled,

    /// <summary>Checked at sending time and found pointless (for example a follow-up already booked).</summary>
    Skipped,
}

/// <summary>
/// One message to one person, written in the same database transaction as the change it is
/// about (a transactional outbox). A background dispatcher sends it when <see cref="SendAfter"/>
/// has passed, retries with growing waits, and records the result. Nothing is sent from inside a
/// request, so a slow mail server never slows the desk down and a failed send is never lost.
/// </summary>
public sealed class Notification : Entity, IHospitalOwned
{
    public const int MaxAttempts = 5;

    private Notification() { }

    public Guid HospitalId { get; private set; }

    public NotificationKind Kind { get; private set; }

    public MessageChannel Channel { get; private set; }

    /// <summary>An email address or an E.164 phone number.</summary>
    public string Recipient { get; private set; } = string.Empty;

    public string Subject { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    /// <summary>True for messages holding a secret (a reset code): the body is wiped once sent or given up.</summary>
    public bool IsSensitive { get; private set; }

    public Guid? PatientId { get; private set; }

    public Guid? AppointmentId { get; private set; }

    public Guid? VisitId { get; private set; }

    public DateTimeOffset SendAfter { get; private set; }

    public NotificationStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public static Notification Create(NotificationKind kind, MessageChannel channel, string recipient, string subject, string body,
        DateTimeOffset sendAfter, DateTimeOffset now, Guid? patientId = null, Guid? appointmentId = null, Guid? visitId = null, bool sensitive = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipient);
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        return new Notification
        {
            Kind = kind,
            Channel = channel,
            Recipient = recipient.Trim(),
            Subject = subject,
            Body = body,
            IsSensitive = sensitive,
            PatientId = patientId,
            AppointmentId = appointmentId,
            VisitId = visitId,
            SendAfter = sendAfter < now ? now : sendAfter,
            Status = NotificationStatus.Pending,
            CreatedAt = now,
        };
    }

    public void MarkSent(DateTimeOffset now)
    {
        Status = NotificationStatus.Sent;
        SentAt = now;
        Attempts++;
        LastError = null;
        Scrub();
    }

    /// <summary>A failed try: waits 1, 2, 4 then 8 minutes before the next, and gives up after <see cref="MaxAttempts"/>.</summary>
    public void MarkFailed(string error, DateTimeOffset now)
    {
        Attempts++;
        LastError = error.Length > 300 ? error[..300] : error;
        if (Attempts >= MaxAttempts)
        {
            Status = NotificationStatus.Failed;
            Scrub();
        }
        else
        {
            SendAfter = now.AddMinutes(Math.Pow(2, Attempts - 1));
        }
    }

    public void Cancel()
    {
        if (Status == NotificationStatus.Pending)
        {
            Status = NotificationStatus.Cancelled;
            Scrub();
        }
    }

    public void Skip(string why)
    {
        Status = NotificationStatus.Skipped;
        LastError = why;
        Scrub();
    }

    /// <summary>Staff send a failed message again. A wiped (sensitive) message cannot be: the person asks for a new code.</summary>
    public void Retry(DateTimeOffset now)
    {
        if (Status != NotificationStatus.Failed)
        {
            throw new BusinessRuleException("not_failed", "Only a message that failed can be sent again.");
        }

        if (IsSensitive)
        {
            throw new BusinessRuleException("sensitive_message", "This message held a one-time code and was removed. Ask the person to request a new code.");
        }

        Status = NotificationStatus.Pending;
        Attempts = 0;
        SendAfter = now;
    }

    private void Scrub()
    {
        if (IsSensitive) Body = "(removed: it held a one-time code)";
    }
}
