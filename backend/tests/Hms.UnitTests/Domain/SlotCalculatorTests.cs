using Hms.Domain.Appointments;
using Hms.Domain.Common;
using Hms.Domain.Scheduling;

namespace Hms.UnitTests.Domain;

public sealed class SlotCalculatorTests
{
    private static readonly TimeZoneInfo Karachi = TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi");
    private static readonly DateOnly Monday = new(2027, 1, 4);
    private static readonly DateTimeOffset LongAgo = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static TimeRange Session(DayOfWeek day, int startHour, int endHour, int endMinute = 0) =>
        new(day, new TimeOnly(startHour, 0), new TimeOnly(endHour, endMinute));

    private static IReadOnlyList<Slot> Run(IReadOnlyList<TimeRange> schedule, int minutes = 15, DateOnly? from = null, DateOnly? to = null,
        IReadOnlySet<DateOnly>? holidays = null, IReadOnlyList<Busy>? busy = null, DateTimeOffset? earliest = null, TimeZoneInfo? zone = null) =>
        SlotCalculator.FreeSlots(schedule, minutes, from ?? Monday, to ?? from ?? Monday, zone ?? Karachi,
            holidays ?? new HashSet<DateOnly>(), busy ?? [], earliest ?? LongAgo);

    [Fact]
    public void Steps_through_each_session_and_drops_a_partial_last_slot()
    {
        var slots = Run([Session(DayOfWeek.Monday, 9, 10, 10)], minutes: 20);
        Assert.Equal(["09:00", "09:20", "09:40"], slots.Select(s => s.LocalStart.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(new DateTimeOffset(2027, 1, 4, 4, 0, 0, TimeSpan.Zero), slots[0].StartsAt);
        Assert.Equal(TimeSpan.FromMinutes(20), slots[0].EndsAt - slots[0].StartsAt);
    }

    [Fact]
    public void Only_the_sessions_weekday_counts_and_split_days_both_appear()
    {
        var slots = Run([Session(DayOfWeek.Monday, 9, 10), Session(DayOfWeek.Monday, 17, 18), Session(DayOfWeek.Tuesday, 9, 10)],
            minutes: 30, from: Monday, to: Monday.AddDays(1));
        Assert.Equal(6, slots.Count);
        Assert.Equal(4, slots.Count(s => s.LocalDate == Monday));
    }

    [Fact]
    public void Holidays_have_no_slots()
    {
        Assert.Empty(Run([Session(DayOfWeek.Monday, 9, 12)], holidays: new HashSet<DateOnly> { Monday }));
    }

    [Fact]
    public void Busy_spans_remove_every_slot_they_touch_but_not_neighbours()
    {
        var nineThirty = new DateTimeOffset(2027, 1, 4, 4, 30, 0, TimeSpan.Zero);
        var slots = Run([Session(DayOfWeek.Monday, 9, 11)], busy: [new Busy(nineThirty, nineThirty.AddMinutes(20))]);
        // 09:30 and 09:45 overlap 09:30-09:50; 09:15 ends as it starts, 10:00 starts after it ends.
        Assert.Equal(["09:00", "09:15", "10:00", "10:15", "10:30", "10:45"],
            slots.Select(s => s.LocalStart.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void Slots_before_the_earliest_allowed_time_are_left_out()
    {
        var earliest = new DateTimeOffset(2027, 1, 4, 5, 10, 0, TimeSpan.Zero); // 10:10 Karachi
        var slots = Run([Session(DayOfWeek.Monday, 9, 11)], earliest: earliest);
        Assert.Equal(["10:15", "10:30", "10:45"], slots.Select(s => s.LocalStart.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void A_session_ending_just_before_midnight_does_not_loop()
    {
        var slots = Run([new TimeRange(DayOfWeek.Monday, new TimeOnly(23, 0), new TimeOnly(23, 59))], minutes: 15);
        Assert.Equal(3, slots.Count);
    }

    [Fact]
    public void Daylight_saving_gaps_are_skipped_and_offsets_follow_the_zone()
    {
        var london = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");
        var changeDay = new DateOnly(2027, 3, 28); // clocks go forward at 01:00
        var slots = Run([new TimeRange(DayOfWeek.Sunday, new TimeOnly(0, 30), new TimeOnly(2, 30))], minutes: 30, from: changeDay, zone: london);
        Assert.Equal(["00:30", "02:00"], slots.Select(s => s.LocalStart.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(1, slots[1].StartsAt.UtcDateTime.Hour);
    }

    [Fact]
    public void Appointment_status_changes_follow_the_table()
    {
        Assert.True(AppointmentTransitions.CanMove(AppointmentStatus.Booked, AppointmentStatus.CheckedIn));
        Assert.True(AppointmentTransitions.CanMove(AppointmentStatus.CheckedIn, AppointmentStatus.InConsultation));
        Assert.True(AppointmentTransitions.CanMove(AppointmentStatus.InConsultation, AppointmentStatus.Completed));
        Assert.False(AppointmentTransitions.CanMove(AppointmentStatus.Completed, AppointmentStatus.Cancelled));
        Assert.False(AppointmentTransitions.CanMove(AppointmentStatus.Cancelled, AppointmentStatus.Booked));
        Assert.False(AppointmentTransitions.CanMove(AppointmentStatus.Booked, AppointmentStatus.Completed));
        Assert.False(AppointmentTransitions.IsActive(AppointmentStatus.NoShow));
    }

    [Fact]
    public void Appointments_check_their_own_rules()
    {
        var now = new DateTimeOffset(2027, 1, 4, 3, 0, 0, TimeSpan.Zero);
        var a = Appointment.Book(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), now.AddHours(3), now.AddHours(3.25),
            Monday, AppointmentSource.Online, " Fever ", 0, Guid.CreateVersion7(), now);
        Assert.Equal(FeeStatus.Waived, a.FeeStatus);
        Assert.Equal("Fever", a.Reason);
        Assert.True(a.PatientCanChange(now, TimeSpan.FromHours(2)));
        Assert.False(a.PatientCanChange(now.AddHours(1.5), TimeSpan.FromHours(2)));
        Assert.Throws<BusinessRuleException>(() => a.Reschedule(a.StartsAt, a.EndsAt, Monday, now));
        a.Cancel(Guid.CreateVersion7(), "Called", now);
        Assert.Throws<BusinessRuleException>(() => a.Reschedule(now.AddHours(5), now.AddHours(5.25), Monday, now));
        Assert.Throws<BusinessRuleException>(() => Appointment.Book(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(),
            now.AddHours(-1), now, Monday, AppointmentSource.Online, null, 100, Guid.CreateVersion7(), now));
    }
}
