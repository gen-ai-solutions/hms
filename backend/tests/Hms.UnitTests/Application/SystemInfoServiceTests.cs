using Hms.Application.SystemStatus;

namespace Hms.UnitTests.Application;

public sealed class SystemInfoServiceTests
{
    /// <summary>A clock frozen at a known moment.</summary>
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Returns_metadata_and_the_clock_time()
    {
        var now = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        var service = new SystemInfoService(new ApplicationMetadata("HMS", "1.2.3"), new FixedTimeProvider(now));

        var info = service.GetSystemInfo();

        Assert.Equal(new SystemInfo("HMS", "1.2.3", now), info);
    }
}
