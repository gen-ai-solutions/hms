using Hms.Domain.Common;
using Hms.Domain.Hospitals;

namespace Hms.UnitTests.Domain;

public sealed class HospitalTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    private static Hospital NewHospital(string slug = "city-hospital") =>
        Hospital.Create("City Hospital", slug, HospitalPlan.Basic, null, null, Now);

    [Fact]
    public void New_hospital_is_active_with_plan_defaults_and_Karachi_time()
    {
        var hospital = NewHospital();

        Assert.Equal(HospitalStatus.Active, hospital.Status);
        Assert.Equal(PlanLimits.DefaultsFor(HospitalPlan.Basic), hospital.Limits);
        Assert.Equal("Asia/Karachi", hospital.TimeZoneId);
        Assert.Equal(Now, hospital.CreatedAt);
    }

    [Theory]
    [InlineData("City-Hospital", "city-hospital")]
    [InlineData("  abc  ", "abc")]
    [InlineData("a1b", "a1b")]
    public void Slug_is_normalised(string input, string expected) =>
        Assert.Equal(expected, NewHospital(input).Slug);

    [Theory]
    [InlineData("ab")]                 // too short
    [InlineData("-city")]              // starts with hyphen
    [InlineData("city-")]              // ends with hyphen
    [InlineData("city--hospital")]     // double hyphen
    [InlineData("city_hospital")]      // underscore
    [InlineData("city hospital")]      // space
    [InlineData("مستشفى")]             // non-latin
    [InlineData("api")]                // reserved
    [InlineData("platform")]           // reserved
    public void Invalid_or_reserved_slugs_are_refused(string slug)
    {
        var error = Assert.Throws<ValidationException>(() => NewHospital(slug));
        Assert.Contains("slug", error.Errors.Keys);
    }

    [Fact]
    public void Slug_longer_than_40_characters_is_refused() =>
        Assert.Throws<ValidationException>(() => NewHospital(new string('a', 41)));

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    public void Name_must_have_two_characters(string name) =>
        Assert.Throws<ValidationException>(() => Hospital.Create(name, "abc", HospitalPlan.Basic, null, null, Now));

    [Fact]
    public void Unknown_time_zone_is_refused()
    {
        var error = Assert.Throws<ValidationException>(() =>
            Hospital.Create("City Hospital", "abc", HospitalPlan.Basic, null, "Mars/Olympus", Now));
        Assert.Contains("timeZoneId", error.Errors.Keys);
    }

    [Fact]
    public void Pause_and_resume()
    {
        var hospital = NewHospital();

        hospital.Pause(Now.AddHours(1));
        Assert.Equal(HospitalStatus.Paused, hospital.Status);
        Assert.Equal(Now.AddHours(1), hospital.PausedAt);

        hospital.Resume(Now.AddHours(2));
        Assert.Equal(HospitalStatus.Active, hospital.Status);
        Assert.Null(hospital.PausedAt);
    }

    [Fact]
    public void Cannot_pause_twice_or_resume_an_active_hospital()
    {
        var hospital = NewHospital();
        Assert.Throws<BusinessRuleException>(() => hospital.Resume(Now));
        hospital.Pause(Now);
        Assert.Throws<BusinessRuleException>(() => hospital.Pause(Now));
    }

    [Fact]
    public void Removed_hospital_cannot_be_changed_or_brought_back()
    {
        var hospital = NewHospital();
        hospital.Pause(Now);
        hospital.Remove(Now);

        Assert.Equal(HospitalStatus.Removed, hospital.Status);
        Assert.Throws<BusinessRuleException>(() => hospital.Resume(Now));
        Assert.Throws<BusinessRuleException>(() => hospital.Remove(Now));
        Assert.Throws<BusinessRuleException>(() => hospital.ChangePlan(HospitalPlan.Premium, null, Now));
        Assert.Throws<BusinessRuleException>(() => hospital.UpdateDetails("New name", null, null, null, null, null, Now));
    }

    [Fact]
    public void Changing_plan_uses_its_defaults_unless_limits_are_given()
    {
        var hospital = NewHospital();

        hospital.ChangePlan(HospitalPlan.Premium, null, Now);
        Assert.Equal(new PlanLimits(null, null, null), hospital.Limits);

        hospital.ChangePlan(HospitalPlan.Standard, new PlanLimits(5, 10, 100), Now);
        Assert.Equal(new PlanLimits(5, 10, 100), hospital.Limits);
    }

    [Theory]
    [InlineData(0, 10, 100, "maxDoctors")]
    [InlineData(5, -1, 100, "maxStaff")]
    [InlineData(5, 10, 0, "maxMonthlyAppointments")]
    [InlineData(20, 10, 100, "maxDoctors")]
    public void Invalid_limits_are_refused(int doctors, int staff, int monthly, string field)
    {
        var error = Assert.Throws<ValidationException>(() => new PlanLimits(doctors, staff, monthly).Validated());
        Assert.Contains(field, error.Errors.Keys);
    }

    [Fact]
    public void Contact_details_are_validated_and_normalised()
    {
        var hospital = NewHospital();
        hospital.UpdateDetails("City Hospital", null, "021 34567890", "info@city.example", " 1 Main Road ", "Karachi", Now);

        Assert.Equal("+922134567890", hospital.ContactPhone);
        Assert.Equal("1 Main Road", hospital.Address);
        Assert.Throws<ValidationException>(() =>
            hospital.UpdateDetails("City Hospital", null, null, "not-an-email", null, null, Now));
    }

    [Fact]
    public void Local_time_uses_the_hospital_time_zone()
    {
        var hospital = NewHospital();
        var local = hospital.ToLocal(new DateTimeOffset(2026, 12, 21, 19, 30, 0, TimeSpan.Zero));

        Assert.Equal(new DateTime(2026, 12, 22, 0, 30, 0), local.DateTime);
        Assert.Equal(TimeSpan.FromHours(5), local.Offset);
    }
}
