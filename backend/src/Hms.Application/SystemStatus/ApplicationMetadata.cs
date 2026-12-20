namespace Hms.Application.SystemStatus;

/// <summary>
/// Facts about the running build, supplied by the host at startup.
/// </summary>
/// <param name="Name">Product name shown to clients.</param>
/// <param name="Version">Build version, taken from the assembly.</param>
public sealed record ApplicationMetadata(string Name, string Version);
