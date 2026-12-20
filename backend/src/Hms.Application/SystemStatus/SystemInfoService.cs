namespace Hms.Application.SystemStatus;

/// <summary>
/// The first, deliberately small use case. It shows the pattern later use cases follow:
/// an interface the API depends on, an implementation that takes what it needs through
/// its constructor, and <see cref="TimeProvider"/> instead of <c>DateTime.UtcNow</c> so
/// tests can control the clock.
/// </summary>
internal sealed class SystemInfoService(ApplicationMetadata metadata, TimeProvider timeProvider)
    : ISystemInfoService
{
    public SystemInfo GetSystemInfo() =>
        new(metadata.Name, metadata.Version, timeProvider.GetUtcNow());
}
