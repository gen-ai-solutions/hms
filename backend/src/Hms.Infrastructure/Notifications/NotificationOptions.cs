namespace Hms.Infrastructure.Notifications;

/// <summary>Settings under "Notifications" in appsettings or environment variables.</summary>
public sealed class NotificationOptions
{
    public const string Section = "Notifications";

    /// <summary>Run the background dispatcher. Tests switch it off and dispatch by hand.</summary>
    public bool DispatcherEnabled { get; set; } = true;

    /// <summary>How often the dispatcher looks for messages that are due.</summary>
    public int PollSeconds { get; set; } = 15;

    /// <summary>Messages handled per round, per API instance.</summary>
    public int BatchSize { get; set; } = 50;

    public EmailOptions Email { get; set; } = new();

    public SmsOptions Sms { get; set; } = new();
}

public sealed class EmailOptions
{
    /// <summary>"Log" writes messages to the server log; "Smtp" sends them through the server below.</summary>
    public string Provider { get; set; } = "Log";

    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 1025;

    public bool UseSsl { get; set; }

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string FromAddress { get; set; } = "no-reply@hms.local";

    public string FromName { get; set; } = "HMS";
}

public sealed class SmsOptions
{
    /// <summary>
    /// "Log" only, for now. A real SMS or WhatsApp gateway is added as another
    /// <c>IMessageSender</c> once the hospital chooses a provider and opens an account.
    /// </summary>
    public string Provider { get; set; } = "Log";
}
