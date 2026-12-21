using System.Collections.Concurrent;
using Hms.Domain.Notifications;
using Hms.Infrastructure.Notifications;

namespace Hms.IntegrationTests.Infrastructure;

/// <summary>Stands in for the email and SMS providers: keeps every message "sent", and can be told to fail.</summary>
public sealed class CapturedMessages
{
    private readonly ConcurrentQueue<OutgoingMessage> _sent = new();

    /// <summary>Recipients whose messages fail, to test retries.</summary>
    public ConcurrentDictionary<string, bool> Failing { get; } = new();

    public IReadOnlyList<OutgoingMessage> To(string recipient) => [.. _sent.Where(m => m.Recipient == recipient)];

    internal void Add(OutgoingMessage message) => _sent.Enqueue(message);

    public IMessageSender For(MessageChannel channel) => new Sender(this, channel);

    private sealed class Sender(CapturedMessages owner, MessageChannel channel) : IMessageSender
    {
        public MessageChannel Channel => channel;

        public Task SendAsync(OutgoingMessage message, CancellationToken ct)
        {
            if (owner.Failing.ContainsKey(message.Recipient))
            {
                throw new InvalidOperationException("The test mail server refused the message.");
            }

            owner.Add(message);
            return Task.CompletedTask;
        }
    }
}
