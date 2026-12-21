using Hms.Application.Abstractions;
using Hms.Domain.Appointments;
using Hms.Domain.Notifications;
using Hms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hms.Infrastructure.Notifications;

/// <summary>Sends the messages that are due. The hosted loop calls it on a timer; tests call it directly.</summary>
public interface INotificationDispatcher
{
    /// <summary>Handles one batch of due messages and returns how many were handled. <paramref name="asOf"/> lets tests look ahead in time.</summary>
    Task<int> DispatchDueAsync(DateTimeOffset? asOf = null, CancellationToken ct = default);
}

/// <summary>
/// Picks due messages with <c>FOR UPDATE SKIP LOCKED</c>, so several API instances can run it
/// at once without sending anything twice. Before sending, a message is checked against the
/// current state (a reminder for an appointment that is no longer booked is skipped). Each
/// result is saved with the row, in the same transaction that held its lock.
/// </summary>
internal sealed partial class NotificationDispatcher(
    IServiceScopeFactory scopes,
    IEnumerable<IMessageSender> senders,
    IOptions<NotificationOptions> options,
    TimeProvider clock,
    ILogger<NotificationDispatcher> logger) : INotificationDispatcher
{
    public async Task<int> DispatchDueAsync(DateTimeOffset? asOf = null, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().UseSystem();
        var db = scope.ServiceProvider.GetRequiredService<HmsDbContext>();
        var now = asOf ?? clock.GetUtcNow();
        var batch = Math.Clamp(options.Value.BatchSize, 1, 500);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var due = await db.Notifications
            .FromSql($"SELECT * FROM notifications WHERE status = 'Pending' AND send_after <= {now} ORDER BY send_after LIMIT {batch} FOR UPDATE SKIP LOCKED")
            .ToListAsync(ct);
        if (due.Count == 0)
        {
            await transaction.CommitAsync(ct);
            return 0;
        }

        var hospitalIds = due.Select(n => n.HospitalId).Distinct().ToList();
        var hospitals = await db.Hospitals.Where(h => hospitalIds.Contains(h.Id)).ToDictionaryAsync(h => h.Id, h => h.Name, ct);
        foreach (var n in due)
        {
            var reason = await StillNeededAsync(db, n, ct);
            if (reason is not null)
            {
                n.Skip(reason);
                continue;
            }

            var sender = senders.FirstOrDefault(s => s.Channel == n.Channel);
            if (sender is null)
            {
                n.MarkFailed($"No sender is set up for {n.Channel}.", now);
                continue;
            }

            try
            {
                await sender.SendAsync(new OutgoingMessage(n.Channel, n.Recipient, n.Subject, n.Body, hospitals.GetValueOrDefault(n.HospitalId)), ct);
                n.MarkSent(clock.GetUtcNow());
            }
#pragma warning disable CA1031 // One bad address or a mail server hiccup must not stop the rest of the batch.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                LogSendFailed(ex, n.Id, n.Channel);
                n.MarkFailed(ex.GetType().Name + ": " + ex.Message, clock.GetUtcNow());
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return due.Count;
    }

    /// <summary>Null when the message should go; otherwise why it is skipped.</summary>
    private static async Task<string?> StillNeededAsync(HmsDbContext db, Notification n, CancellationToken ct)
    {
        switch (n.Kind)
        {
            case NotificationKind.Reminder24Hours or NotificationKind.Reminder2Hours:
                var status = await db.Appointments.Where(a => a.Id == n.AppointmentId).Select(a => (AppointmentStatus?)a.Status).FirstOrDefaultAsync(ct);
                return status == AppointmentStatus.Booked ? null : "The appointment is no longer booked.";
            case NotificationKind.FollowUpDue:
                var visit = await db.Appointments.Where(a => a.Id == n.AppointmentId).Select(a => new { a.PatientId, a.DoctorId, a.StartsAt }).FirstOrDefaultAsync(ct);
                if (visit is null) return "The visit's appointment no longer exists.";
                var booked = await db.Appointments.AnyAsync(a => a.PatientId == visit.PatientId && a.DoctorId == visit.DoctorId && a.StartsAt > visit.StartsAt
                    && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow, ct);
                return booked ? "The follow-up is already booked." : null;
            default:
                return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sending notification {NotificationId} by {Channel} failed; it will be retried.")]
    private partial void LogSendFailed(Exception ex, Guid notificationId, MessageChannel channel);
}

/// <summary>Runs the dispatcher on a timer for as long as the API runs.</summary>
internal sealed partial class NotificationDispatcherHostedService(
    INotificationDispatcher dispatcher, IOptions<NotificationOptions> options, ILogger<NotificationDispatcherHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.DispatcherEnabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Clamp(options.Value.PollSeconds, 1, 3600)));
        do
        {
            try
            {
                // Keep going while there is a full batch waiting, then wait for the next tick.
                while (await dispatcher.DispatchDueAsync(ct: stoppingToken) >= options.Value.BatchSize && !stoppingToken.IsCancellationRequested)
                {
                }
            }
#pragma warning disable CA1031 // The database may be briefly unavailable; the next tick tries again.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                LogRoundFailed(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A notification round failed; trying again at the next tick.")]
    private partial void LogRoundFailed(Exception ex);
}
