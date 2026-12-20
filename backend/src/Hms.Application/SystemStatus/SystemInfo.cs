namespace Hms.Application.SystemStatus;

/// <summary>What <see cref="ISystemInfoService"/> returns.</summary>
/// <param name="Name">Product name.</param>
/// <param name="Version">Build version.</param>
/// <param name="ServerTimeUtc">The server's current time in UTC. All times are stored in UTC
/// and shown to people in their hospital's time zone (Asia/Karachi by default).</param>
public sealed record SystemInfo(string Name, string Version, DateTimeOffset ServerTimeUtc);
