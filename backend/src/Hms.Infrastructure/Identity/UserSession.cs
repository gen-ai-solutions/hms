namespace Hms.Infrastructure.Identity;

/// <summary>
/// A server-side record of one login. The session cookie only carries this id; the
/// server decides on every request whether the session is still valid.
/// </summary>
/// <remarks>
/// This is what makes "staff are logged out after 30 minutes idle" reliable even though
/// the web app talks to the API from its server (where the cookie cannot be refreshed),
/// and it lets an account be logged out everywhere at once (disabling a user, changing a
/// password). Holds no patient data, so it is not tenant-filtered.
/// </remarks>
public sealed class UserSession
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public Guid? HospitalId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    /// <summary>Absolute end, however active the session is.</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Idle limit in minutes, fixed at login from the user's role.</summary>
    public int IdleTimeoutMinutes { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public string? RevokedReason { get; set; }

    public string? IpAddress { get; set; }

    public string? UserAgent { get; set; }

    public bool IsValidAt(DateTimeOffset now) =>
        RevokedAt is null && now < ExpiresAt && now - LastSeenAt < TimeSpan.FromMinutes(IdleTimeoutMinutes);
}
