using Hms.Domain.Common;
using Hms.Domain.Notifications;

namespace Hms.UnitTests.Domain;

public sealed class NotificationTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 4, 5, 0, 0, TimeSpan.Zero);

    private static Notification Message(bool sensitive = false, DateTimeOffset? sendAfter = null) =>
        Notification.Create(NotificationKind.BookingConfirmed, MessageChannel.Sms, "+923451234567", "Subject", "Your code is 123456", sendAfter ?? Now, Now,
            sensitive: sensitive);

    [Fact]
    public void A_time_already_passed_means_send_now()
    {
        Assert.Equal(Now, Message(sendAfter: Now.AddHours(-3)).SendAfter);
        Assert.Equal(NotificationStatus.Pending, Message().Status);
    }

    [Fact]
    public void Failures_wait_one_two_four_eight_minutes_then_give_up()
    {
        var n = Message();
        var waits = new List<double>();
        for (var i = 0; i < 4; i++)
        {
            n.MarkFailed("refused", Now);
            waits.Add((n.SendAfter - Now).TotalMinutes);
        }

        Assert.Equal([1, 2, 4, 8], waits);
        Assert.Equal(NotificationStatus.Pending, n.Status);
        n.MarkFailed(new string('x', 500), Now);
        Assert.Equal((NotificationStatus.Failed, 5, 300), (n.Status, n.Attempts, n.LastError!.Length));

        n.Retry(Now);
        Assert.Equal((NotificationStatus.Pending, 0), (n.Status, n.Attempts));
        Assert.Equal("not_failed", Assert.Throws<BusinessRuleException>(() => n.Retry(Now)).Code);
    }

    [Fact]
    public void Sensitive_bodies_are_wiped_once_sent_cancelled_skipped_or_given_up_and_cannot_be_resent()
    {
        var sent = Message(sensitive: true);
        sent.MarkSent(Now);
        Assert.DoesNotContain("123456", sent.Body, StringComparison.Ordinal);

        var cancelled = Message(sensitive: true);
        cancelled.Cancel();
        Assert.DoesNotContain("123456", cancelled.Body, StringComparison.Ordinal);

        var failed = Message(sensitive: true);
        for (var i = 0; i < Notification.MaxAttempts; i++) failed.MarkFailed("refused", Now);
        Assert.DoesNotContain("123456", failed.Body, StringComparison.Ordinal);
        Assert.Equal("sensitive_message", Assert.Throws<BusinessRuleException>(() => failed.Retry(Now)).Code);

        var ordinary = Message();
        ordinary.MarkSent(Now);
        Assert.Contains("123456", ordinary.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_pending_messages_are_cancelled()
    {
        var n = Message();
        n.MarkSent(Now);
        n.Cancel();
        Assert.Equal(NotificationStatus.Sent, n.Status);
    }
}
