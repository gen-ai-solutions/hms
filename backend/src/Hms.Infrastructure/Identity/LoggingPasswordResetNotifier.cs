using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Hms.Infrastructure.Identity;

/// <summary>
/// Stand-in for sending reset codes until Stage 7 adds email and text messages. In
/// Development the code is written to the server log so the flow can be tried; anywhere
/// else only the fact that a code was issued is logged, never the code.
/// </summary>
internal sealed partial class LoggingPasswordResetNotifier(IHostEnvironment environment, ILogger<LoggingPasswordResetNotifier> logger)
    : IPasswordResetNotifier
{
    public Task SendAsync(ApplicationUser user, string code, TimeSpan validFor, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (environment.IsDevelopment())
        {
            LogCodeForDevelopment(user.Id, code, (int)validFor.TotalMinutes);
        }
        else
        {
            LogCodeIssued(user.Id);
        }

        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DEVELOPMENT ONLY: password reset code for user {UserId} is {Code} (valid {Minutes} minutes).")]
    private partial void LogCodeForDevelopment(Guid userId, string code, int minutes);

    [LoggerMessage(Level = LogLevel.Information, Message = "Password reset code issued for user {UserId}. No delivery channel is set up yet.")]
    private partial void LogCodeIssued(Guid userId);
}
