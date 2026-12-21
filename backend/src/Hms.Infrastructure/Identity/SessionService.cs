using Hms.Application.Identity;
using Hms.Domain.Identity;
using Hms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hms.Infrastructure.Identity;

/// <summary>Creates, checks and ends server-side sessions (see <see cref="UserSession"/>).</summary>
public interface ISessionService
{
    Task<UserSession> StartAsync(ApplicationUser user, string? ipAddress, string? userAgent, CancellationToken ct = default);

    /// <summary>True if the session may continue. Refreshes its last-seen time at most once a minute.</summary>
    Task<bool> ValidateAndTouchAsync(Guid sessionId, Guid userId, CancellationToken ct = default);

    Task EndAsync(Guid sessionId, string reason, CancellationToken ct = default);

    /// <summary>Logs a user out everywhere (password changed, account disabled).</summary>
    Task EndAllForUserAsync(Guid userId, string reason, Guid? exceptSessionId = null, CancellationToken ct = default);
}

internal sealed class SessionService(HmsDbContext db, TimeProvider clock) : ISessionService, Hms.Application.Abstractions.ISessionRevoker
{
    /// <summary>Idle limits from the plan: staff 30 minutes. Patients get longer, but not unlimited.</summary>
    public static TimeSpan IdleTimeoutFor(UserRole role) =>
        role == UserRole.Patient ? TimeSpan.FromHours(8) : TimeSpan.FromMinutes(30);

    /// <summary>A session ends after this long however active it is.</summary>
    public static TimeSpan AbsoluteLifetimeFor(UserRole role) =>
        role == UserRole.Patient ? TimeSpan.FromDays(7) : TimeSpan.FromHours(12);

    public async Task<UserSession> StartAsync(ApplicationUser user, string? ipAddress, string? userAgent, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        var now = clock.GetUtcNow();
        var session = new UserSession
        {
            UserId = user.Id,
            HospitalId = user.HospitalId,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now + AbsoluteLifetimeFor(user.Role),
            IdleTimeoutMinutes = (int)IdleTimeoutFor(user.Role).TotalMinutes,
            IpAddress = Truncate(ipAddress, 64),
            UserAgent = Truncate(userAgent, 300),
        };
        db.UserSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return session;
    }

    public async Task<bool> ValidateAndTouchAsync(Guid sessionId, Guid userId, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);
        if (session is null || !session.IsValidAt(now))
        {
            return false;
        }

        // Writing on every request would be wasteful; a minute's precision is plenty for a 30-minute limit.
        if (now - session.LastSeenAt > TimeSpan.FromMinutes(1))
        {
            session.LastSeenAt = now;
            await db.SaveChangesAsync(ct);
        }

        return true;
    }

    public async Task EndAsync(Guid sessionId, string reason, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        await db.UserSessions
            .Where(s => s.Id == sessionId && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now).SetProperty(x => x.RevokedReason, reason), ct);
    }

    public async Task EndAllForUserAsync(Guid userId, string reason, Guid? exceptSessionId = null, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        await db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null && s.Id != exceptSessionId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now).SetProperty(x => x.RevokedReason, reason), ct);
    }

    private static string? Truncate(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..max];
}
