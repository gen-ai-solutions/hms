using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Application.Notifications;
using Hms.Domain.Notifications;
using Hms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hms.Infrastructure.Notifications;

/// <summary>
/// Sends password reset codes as a text to the account's phone, through the outbox. The
/// message is marked sensitive, so the code is wiped from the table once it has been sent
/// (or given up), and it is never shown in the outbox screen.
/// </summary>
internal sealed class OutboxPasswordResetNotifier(HmsDbContext db, TimeProvider clock) : IPasswordResetNotifier
{
    public async Task SendAsync(ApplicationUser user, string code, TimeSpan validFor, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.HospitalId is not { } hospitalId || string.IsNullOrEmpty(user.PhoneNumber)) return;
        var hospital = await db.Hospitals.Where(h => h.Id == hospitalId).Select(h => h.Name).SingleAsync(ct);
        var (subject, body) = MessageTemplates.PasswordResetCode(hospital, code, validFor);
        var now = clock.GetUtcNow();
        db.Notifications.Add(Notification.Create(NotificationKind.PasswordResetCode, MessageChannel.Sms, user.PhoneNumber, subject, body, now, now,
            sensitive: true));
        await db.SaveChangesAsync(ct);
    }
}
