using System.Collections.Concurrent;
using Hms.Application.Abstractions;
using Hms.Application.Identity;

namespace Hms.IntegrationTests.Infrastructure;

/// <summary>Stands in for the email/text sender: keeps the last reset code per phone number.</summary>
public sealed class CapturedResetCodes : IPasswordResetNotifier
{
    private readonly ConcurrentDictionary<string, List<string>> _codes = new();

    public Task SendAsync(ApplicationUser user, string code, TimeSpan validFor, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        var list = _codes.GetOrAdd(user.UserName!, _ => []);
        lock (list)
        {
            list.Add(code);
        }

        return Task.CompletedTask;
    }

    public IReadOnlyList<string> For(Guid hospitalId, string e164Phone) =>
        _codes.TryGetValue($"{hospitalId:N}:{e164Phone}", out var list) ? [.. list] : [];
}
