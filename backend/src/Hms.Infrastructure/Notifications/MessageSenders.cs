using System.Net;
using System.Net.Mail;
using Hms.Domain.Notifications;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hms.Infrastructure.Notifications;

/// <summary>A message ready to go out on one channel.</summary>
public sealed record OutgoingMessage(MessageChannel Channel, string Recipient, string Subject, string Body, string? HospitalName);

/// <summary>Sends messages on one channel. One implementation per channel and provider (adapter pattern).</summary>
public interface IMessageSender
{
    MessageChannel Channel { get; }

    Task SendAsync(OutgoingMessage message, CancellationToken ct);
}

/// <summary>
/// Writes the message to the server log instead of sending it: for development, and until a
/// provider is chosen. Outside Development the body (which can hold a name or a reset code)
/// is left out, because logs are read more widely than the outbox.
/// </summary>
internal sealed partial class LogMessageSender(MessageChannel channel, IHostEnvironment environment, ILogger<LogMessageSender> logger) : IMessageSender
{
    public MessageChannel Channel { get; } = channel;

    public Task SendAsync(OutgoingMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (logger.IsEnabled(LogLevel.Information))
        {
            var body = environment.IsDevelopment() ? message.Body : "(body not logged outside development)";
            var recipient = Mask(message.Recipient);
            LogMessage(Channel, recipient, message.Subject, body);
        }

        return Task.CompletedTask;
    }

    internal static string Mask(string recipient) =>
        recipient.Length <= 4 ? "****" : string.Concat(new string('*', recipient.Length - 4), recipient.AsSpan(recipient.Length - 4));

    [LoggerMessage(Level = LogLevel.Information, Message = "Message by {Channel} to {Recipient}: {Subject} | {Body}")]
    private partial void LogMessage(MessageChannel channel, string recipient, string subject, string body);
}

/// <summary>Email through an SMTP server (Mailpit locally; the hospital's provider in production).</summary>
internal sealed class SmtpEmailSender(IOptions<NotificationOptions> options) : IMessageSender
{
    public MessageChannel Channel => MessageChannel.Email;

    public async Task SendAsync(OutgoingMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        var o = options.Value.Email;
        using var client = new SmtpClient(o.Host, o.Port) { EnableSsl = o.UseSsl, DeliveryMethod = SmtpDeliveryMethod.Network };
        if (!string.IsNullOrEmpty(o.UserName))
        {
            client.Credentials = new NetworkCredential(o.UserName, o.Password);
        }

        var fromName = message.HospitalName is { Length: > 0 } hospital ? $"{hospital} via {o.FromName}" : o.FromName;
        using var mail = new MailMessage(new MailAddress(o.FromAddress, fromName), new MailAddress(message.Recipient))
        {
            Subject = message.Subject,
            Body = message.Body,
            IsBodyHtml = false,
        };
        await client.SendMailAsync(mail, ct);
    }
}
