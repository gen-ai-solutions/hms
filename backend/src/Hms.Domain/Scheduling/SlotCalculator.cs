namespace Hms.Domain.Scheduling;

/// <summary>A bookable time, as a real instant plus the hospital's local wall-clock time.</summary>
public sealed record Slot(DateTimeOffset StartsAt, DateTimeOffset EndsAt, DateOnly LocalDate, TimeOnly LocalStart);

/// <summary>A span of real time that blocks slots (approved time off, an existing appointment).</summary>
public readonly record struct Busy(DateTimeOffset From, DateTimeOffset To);

/// <summary>
/// Works out a doctor's free slots. Pure: everything it needs is passed in, so it is
/// tested without a database.
/// </summary>
/// <remarks>
/// For each local day in the range: skip holidays; for each weekly session on that
/// weekday, step through it in appointment-length steps from its start, dropping a
/// partial last step; turn each local time into an instant with the hospital's time
/// zone (skipping times a daylight-saving change removes); drop slots that start
/// before <c>earliest</c>, or that overlap any busy span.
/// </remarks>
public static class SlotCalculator
{
    public static IReadOnlyList<Slot> FreeSlots(
        IReadOnlyList<TimeRange> schedule,
        int slotMinutes,
        DateOnly fromDate,
        DateOnly toDate,
        TimeZoneInfo zone,
        IReadOnlySet<DateOnly> holidays,
        IReadOnlyList<Busy> busy,
        DateTimeOffset earliest)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(holidays);
        ArgumentNullException.ThrowIfNull(busy);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(slotMinutes);

        var step = TimeSpan.FromMinutes(slotMinutes);
        var sortedBusy = busy.OrderBy(b => b.From).ToArray();
        var slots = new List<Slot>();
        for (var day = fromDate; day <= toDate; day = day.AddDays(1))
        {
            if (holidays.Contains(day)) continue;
            foreach (var session in schedule.Where(s => s.Day == day.DayOfWeek).OrderBy(s => s.Start))
            {
                for (var start = session.Start; start.Add(step) <= session.End && start.Add(step) > start; start = start.Add(step))
                {
                    var local = day.ToDateTime(start, DateTimeKind.Unspecified);
                    if (zone.IsInvalidTime(local)) continue;
                    var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
                    var startsAt = new DateTimeOffset(local, offset).ToUniversalTime();
                    var endsAt = startsAt + step;
                    if (startsAt < earliest) continue;
                    if (Overlaps(sortedBusy, startsAt, endsAt)) continue;
                    slots.Add(new Slot(startsAt, endsAt, day, start));
                }

                // TimeOnly wraps at midnight; the loop guard above stops a session ending at 24:00 from looping.
            }
        }

        return slots;
    }

    private static bool Overlaps(Busy[] busy, DateTimeOffset start, DateTimeOffset end)
    {
        foreach (var b in busy)
        {
            if (b.From >= end) break;
            if (start < b.To && b.From < end) return true;
        }

        return false;
    }
}
