using Hms.Application.Hospitals;
using Hms.Domain.Common;
using Hms.Domain.Doctors;
using Hms.Domain.Scheduling;

namespace Hms.UnitTests.Domain;

public sealed class SchedulingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
    private static TimeRange R(DayOfWeek d, string s, string e) =>
        new(d, TimeOnly.Parse(s, System.Globalization.CultureInfo.InvariantCulture), TimeOnly.Parse(e, System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void Weekly_hours_are_sorted_monday_first_and_allow_split_days()
    {
        var list = WeeklyHours.Validate([R(DayOfWeek.Sunday, "10:00", "12:00"), R(DayOfWeek.Monday, "17:00", "21:00"), R(DayOfWeek.Monday, "09:00", "13:00")], "h");
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Monday, DayOfWeek.Sunday], list.Select(r => r.Day));
        Assert.Equal(new TimeOnly(9, 0), list[0].Start);
    }

    [Fact]
    public void Touching_periods_are_fine_but_overlaps_and_backwards_times_are_not()
    {
        WeeklyHours.Validate([R(DayOfWeek.Monday, "09:00", "13:00"), R(DayOfWeek.Monday, "13:00", "15:00")], "h");
        Assert.Throws<ValidationException>(() => WeeklyHours.Validate([R(DayOfWeek.Monday, "09:00", "13:00"), R(DayOfWeek.Monday, "12:59", "15:00")], "h"));
        Assert.Throws<ValidationException>(() => WeeklyHours.Validate([R(DayOfWeek.Monday, "13:00", "09:00")], "h"));
        Assert.Throws<ValidationException>(() => WeeklyHours.Validate([R(DayOfWeek.Monday, "09:00", "09:00")], "h"));
    }

    [Fact]
    public void At_most_four_periods_a_day()
    {
        var five = Enumerable.Range(0, 5).Select(i => R(DayOfWeek.Friday, $"{8 + (i * 2):00}:00", $"{9 + (i * 2):00}:00"));
        Assert.Throws<ValidationException>(() => WeeklyHours.Validate(five, "h"));
    }

    [Fact]
    public void No_hours_means_no_limit_and_closed_days_block_sessions()
    {
        Assert.True(WeeklyHours.Allows(null, DayOfWeek.Sunday, new TimeOnly(1, 0), new TimeOnly(2, 0)));
        var hours = WeeklyHours.Validate([R(DayOfWeek.Monday, "09:00", "17:00")], "h");
        Assert.True(WeeklyHours.Allows(hours, DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(17, 0)));
        Assert.False(WeeklyHours.Allows(hours, DayOfWeek.Monday, new TimeOnly(8, 59), new TimeOnly(10, 0)));
        Assert.False(WeeklyHours.Allows(hours, DayOfWeek.Tuesday, new TimeOnly(10, 0), new TimeOnly(11, 0)));
    }

    [Fact]
    public void A_session_must_lie_inside_one_open_period_not_across_a_break()
    {
        var doctor = new Doctor(Guid.CreateVersion7(), Guid.CreateVersion7());
        doctor.UpdateProfile(Guid.CreateVersion7(), "Medicine", null, "12345-P", 1000, 15, true, null);
        var hours = WeeklyHours.Validate([R(DayOfWeek.Monday, "09:00", "13:00"), R(DayOfWeek.Monday, "14:00", "17:00")], "h");
        Assert.Throws<ValidationException>(() => doctor.SetSchedule([R(DayOfWeek.Monday, "12:00", "15:00")], hours));
        doctor.SetSchedule([R(DayOfWeek.Monday, "09:00", "13:00"), R(DayOfWeek.Monday, "14:00", "17:00")], hours);
        Assert.Equal(2, doctor.Schedule.Count);
    }

    [Theory]
    [InlineData("pmdc 1", 100, 15, "registrationNumber")]
    [InlineData("12345-P", 100.5, 15, "consultationFee")]
    [InlineData("12345-P", 100, 3, "slotMinutes")]
    [InlineData("12345-P", 100, 17, "slotMinutes")]
    public void Doctor_profile_rules(string registration, decimal fee, int slot, string field)
    {
        var doctor = new Doctor(Guid.CreateVersion7(), Guid.CreateVersion7());
        var error = Assert.Throws<ValidationException>(() => doctor.UpdateProfile(Guid.CreateVersion7(), "Medicine", null, registration, fee, slot, true, null));
        Assert.True(error.Errors.ContainsKey(field));
    }

    [Fact]
    public void Registration_numbers_are_stored_in_capitals()
    {
        var doctor = new Doctor(Guid.CreateVersion7(), Guid.CreateVersion7());
        doctor.UpdateProfile(Guid.CreateVersion7(), "Medicine", null, " 12345-p ", 0, 15, true, null);
        Assert.Equal("12345-P", doctor.RegistrationNumber);
    }

    [Fact]
    public void Time_off_moves_through_its_states_once()
    {
        var t = TimeOff.Request(Guid.CreateVersion7(), Now.AddDays(1), Now.AddDays(2), new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 22),
            true, "Leave", Guid.CreateVersion7(), Now);
        Assert.True(t.IsLive);
        t.Approve(Guid.CreateVersion7(), null, Now);
        Assert.Throws<BusinessRuleException>(() => t.Decline(Guid.CreateVersion7(), null, Now));
        t.Cancel(Guid.CreateVersion7(), Now);
        Assert.False(t.IsLive);
        Assert.Throws<BusinessRuleException>(() => t.Cancel(Guid.CreateVersion7(), Now));
    }

    [Fact]
    public void Time_off_that_has_ended_cannot_be_cancelled_or_created()
    {
        Assert.Throws<ValidationException>(() => TimeOff.Request(Guid.CreateVersion7(), Now.AddDays(-2), Now.AddDays(-1),
            default, default, true, null, Guid.CreateVersion7(), Now));
        var t = TimeOff.Request(Guid.CreateVersion7(), Now.AddHours(1), Now.AddHours(2), default, default, false, null, Guid.CreateVersion7(), Now);
        Assert.Throws<BusinessRuleException>(() => t.Cancel(Guid.CreateVersion7(), Now.AddHours(3)));
    }

    [Fact]
    public void Local_times_become_instants_in_the_hospitals_zone()
    {
        var karachi = HospitalClock.ToUtc(new DateOnly(2026, 12, 21), new TimeOnly(9, 0), "Asia/Karachi");
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 4, 0, 0, TimeSpan.Zero), karachi);

        // London skips 01:00-02:00 on the last Sunday of March.
        Assert.Throws<ValidationException>(() => HospitalClock.ToUtc(new DateOnly(2026, 3, 29), new TimeOnly(1, 30), "Europe/London"));
        var summer = HospitalClock.ToUtc(new DateOnly(2026, 7, 1), new TimeOnly(9, 0), "Europe/London");
        Assert.Equal(8, summer.Hour);
    }
}
