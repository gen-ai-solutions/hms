using Hms.Domain.Common;

namespace Hms.Domain.Scheduling;

/// <summary>One open period on a weekday, in the hospital's local time (for example Monday 09:00 to 13:00).</summary>
public sealed record TimeRange(DayOfWeek Day, TimeOnly Start, TimeOnly End)
{
    public TimeSpan Length => End - Start;

    public bool Overlaps(TimeRange other) => Day == other.Day && Start < other.End && other.Start < End;

    public bool Covers(DayOfWeek day, TimeOnly start, TimeOnly end) => Day == day && Start <= start && end <= End;
}

/// <summary>
/// A weekly pattern of open periods, such as a hospital's or department's opening hours.
/// A day may have several periods (a morning and an evening clinic); a day with none is
/// closed. Periods on one day may not overlap. Times are local wall-clock times: the
/// hospital's time zone turns them into real instants when slots are worked out.
/// </summary>
public static class WeeklyHours
{
    public const int MaxRangesPerDay = 4;

    /// <summary>Checks and sorts a set of periods. <paramref name="field"/> names the field for errors.</summary>
    public static IReadOnlyList<TimeRange> Validate(IEnumerable<TimeRange>? ranges, string field)
    {
        var list = (ranges ?? []).OrderBy(r => r.Day == DayOfWeek.Sunday ? 7 : (int)r.Day).ThenBy(r => r.Start).ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var r = list[i];
            if (!Enum.IsDefined(r.Day))
            {
                throw new ValidationException($"{field}[{i}]", "Choose a day of the week.");
            }

            if (r.End <= r.Start)
            {
                // Overnight periods are not supported: split them at midnight.
                throw new ValidationException($"{field}[{i}]", $"On {r.Day} the end time must be after the start time.");
            }

            if (i > 0 && list[i - 1].Overlaps(r))
            {
                throw new ValidationException($"{field}[{i}]", $"Two periods on {r.Day} overlap.");
            }
        }

        if (list.GroupBy(r => r.Day).Any(g => g.Count() > MaxRangesPerDay))
        {
            throw new ValidationException(field, $"Use at most {MaxRangesPerDay} periods a day.");
        }

        return list;
    }

    /// <summary>True when <paramref name="hours"/> is null (no limit) or one period covers the whole span.</summary>
    public static bool Allows(IReadOnlyList<TimeRange>? hours, DayOfWeek day, TimeOnly start, TimeOnly end) =>
        hours is null || hours.Any(h => h.Covers(day, start, end));
}
