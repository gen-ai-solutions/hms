namespace Hms.Infrastructure.Persistence;

/// <summary>A per-hospital running number (see <see cref="HospitalCounters"/>).</summary>
public sealed class HospitalCounter
{
    public Guid HospitalId { get; set; }

    public string Name { get; set; } = string.Empty;

    public long Value { get; set; }
}
