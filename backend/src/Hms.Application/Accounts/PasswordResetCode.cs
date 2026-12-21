using System.Security.Cryptography;
using System.Text;
using Hms.Domain.Common;

namespace Hms.Application.Accounts;

/// <summary>
/// A one-time code for resetting a forgotten password. Only a hash is stored, the code
/// expires after 15 minutes, and five wrong guesses burn it.
/// </summary>
public sealed class PasswordResetCode : IHospitalOwned
{
    public const int MaxAttempts = 5;
    public static readonly TimeSpan ValidFor = TimeSpan.FromMinutes(15);

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid HospitalId { get; private set; }

    public Guid UserId { get; private set; }

    public string CodeHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    /// <summary>Creates a code; returns the entity and the plain six-digit code (shown once, never stored).</summary>
    public static (PasswordResetCode Entity, string Code) Issue(Guid userId, DateTimeOffset now)
    {
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        return (new PasswordResetCode
        {
            UserId = userId,
            CodeHash = Hash(userId, code),
            CreatedAt = now,
            ExpiresAt = now + ValidFor,
        }, code);
    }

    public bool IsUsable(DateTimeOffset now) => UsedAt is null && now < ExpiresAt && Attempts < MaxAttempts;

    /// <summary>Counts the attempt; true if the code matches and is still usable.</summary>
    public bool TryUse(string? code, DateTimeOffset now)
    {
        if (!IsUsable(now))
        {
            return false;
        }

        Attempts++;
        var candidate = Encoding.UTF8.GetBytes(Hash(UserId, (code ?? string.Empty).Trim()));
        var expected = Encoding.UTF8.GetBytes(CodeHash);
        // Constant-time comparison: response time does not reveal how many characters matched.
        if (!CryptographicOperations.FixedTimeEquals(candidate, expected))
        {
            return false;
        }

        UsedAt = now;
        return true;
    }

    private static string Hash(Guid userId, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{userId:N}:{code}")));
}
