using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Domain.Common;
using Hms.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hms.Infrastructure.Identity;

/// <summary>Settings for the first platform owner account (section <c>Platform:Owner</c>).</summary>
public sealed class PlatformOwnerOptions
{
    public const string SectionName = "Platform:Owner";

    public string? Phone { get; set; }

    /// <summary>Initial password. Supply it through an environment variable or secret store, never a committed file
    /// (only the local development settings file carries a throwaway one).</summary>
    public string? Password { get; set; }

    public string FullName { get; set; } = "Platform Owner";

    /// <summary>When true the owner must choose a new password at first login.</summary>
    public bool MustChangePassword { get; set; } = true;
}

/// <summary>
/// Creates the platform owner account at startup if no platform owner exists yet and
/// <see cref="PlatformOwnerOptions"/> are configured. Runs after migrations. Never changes
/// an existing account, so a configured password cannot silently reset a live one.
/// </summary>
internal sealed partial class PlatformOwnerSeeder(
    IServiceScopeFactory scopeFactory,
    IOptions<PlatformOwnerOptions> options,
    TimeProvider clock,
    ILogger<PlatformOwnerSeeder> logger) : IHostedLifecycleService
{
    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.Phone) || string.IsNullOrWhiteSpace(settings.Password))
        {
            LogNotConfigured(logger);
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().UsePlatform();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        if (users.Users.Any(u => u.Role == UserRole.PlatformOwner))
        {
            return;
        }

        var owner = ApplicationUser.Create(null, UserRole.PlatformOwner, PhoneNumber.ParseMobile(settings.Phone),
            settings.FullName, clock.GetUtcNow());
        owner.MustChangePassword = settings.MustChangePassword;

        var result = await users.CreateAsync(owner, settings.Password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not create the platform owner: " + string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        LogCreated(logger, owner.PhoneNumber!);
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Platform owner is not configured (Platform:Owner:Phone and :Password); none was created")]
    private static partial void LogNotConfigured(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Created the platform owner account for {Phone}")]
    private static partial void LogCreated(ILogger logger, string phone);
}
