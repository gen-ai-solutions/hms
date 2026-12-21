using Hms.Domain.Common;

namespace Hms.Application.Hospitals;

/// <summary>
/// Converts between a hospital's wall-clock time and real instants. Schedules are kept
/// as local times ("Monday 09:00"); appointments and time off are stored as UTC instants.
/// </summary>
public static class HospitalClock
{
    public static TimeZoneInfo Zone(string timeZoneId) => TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

    /// <summary>The instant a local date and time happen in the hospital's zone.</summary>
    /// <exception cref="ValidationException">When the local time does not exist (skipped by a daylight-saving change).</exception>
    public static DateTimeOffset ToUtc(DateOnly date, TimeOnly time, string timeZoneId, string field = "time")
    {
        var zone = Zone(timeZoneId);
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            throw new ValidationException(field, "This time does not exist on that day because the clocks change.");
        }

        // An ambiguous time (clocks going back) takes the earlier of the two instants.
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    public static DateTimeOffset ToLocal(DateTimeOffset utc, string timeZoneId) => TimeZoneInfo.ConvertTime(utc, Zone(timeZoneId));

    public static DateOnly Today(TimeProvider clock, string timeZoneId) =>
        DateOnly.FromDateTime(ToLocal(clock.GetUtcNow(), timeZoneId).DateTime);
}
