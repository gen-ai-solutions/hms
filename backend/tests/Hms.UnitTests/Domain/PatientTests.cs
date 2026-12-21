using Hms.Domain.Common;
using Hms.Domain.Patients;

namespace Hms.UnitTests.Domain;

public sealed class PatientTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
    private static readonly PhoneNumber Phone = PhoneNumber.Parse("03001234567");

    private static Patient NewPatient(DateOnly? dob = null) =>
        Patient.Create("MRN-000001", Guid.CreateVersion7(), true, "Ali Raza", Phone, dob ?? new DateOnly(1990, 5, 17), Sex.Male, Now);

    [Theory]
    [InlineData(2026, 12, 21, 36)]
    [InlineData(2027, 5, 16, 36)]
    [InlineData(2027, 5, 17, 37)]
    public void Age_counts_whole_years_and_birthdays(int y, int m, int d, int expected) =>
        Assert.Equal(expected, NewPatient().AgeOn(new DateOnly(y, m, d)));

    [Fact]
    public void Leap_day_babies_turn_a_year_older_on_the_first_of_march() =>
        Assert.Equal(1, NewPatient(new DateOnly(2024, 2, 29)).AgeOn(new DateOnly(2025, 3, 1)));

    [Fact]
    public void A_newborn_is_age_zero_and_a_birth_today_in_an_earlier_time_zone_is_accepted()
    {
        var baby = NewPatient(new DateOnly(2026, 12, 22)); // tomorrow in UTC = today in Karachi late evening
        Assert.Equal(0, baby.AgeOn(new DateOnly(2026, 12, 22)));
    }

    [Fact]
    public void Future_or_impossibly_old_dates_of_birth_are_refused()
    {
        Assert.Throws<ValidationException>(() => NewPatient(new DateOnly(2027, 1, 5)));
        Assert.Throws<ValidationException>(() => NewPatient(new DateOnly(1899, 12, 31)));
    }

    [Fact]
    public void Account_holder_needs_an_account()
    {
        var walkIn = Patient.Create("MRN-000002", null, true, "Walk In", Phone, new DateOnly(1970, 1, 1), Sex.Female, Now);
        Assert.False(walkIn.IsAccountHolder);
    }

    [Fact]
    public void No_known_allergies_and_a_list_of_allergies_cannot_both_be_set()
    {
        var patient = NewPatient();
        var aspirin = PatientAllergy.Create("aspirin", AllergySeverity.Moderate, null, 0);
        Assert.Throws<ValidationException>(() => patient.SetAllergies([aspirin], noKnownAllergies: true, Now));
        patient.SetAllergies([], noKnownAllergies: true, Now);
        Assert.True(patient.NoKnownAllergies);
    }

    [Fact]
    public void The_same_coded_allergy_twice_is_refused_but_several_other_allergies_are_fine()
    {
        var patient = NewPatient();
        var a = PatientAllergy.Create("aspirin", AllergySeverity.Mild, null, 0);
        Assert.Throws<ValidationException>(() => patient.SetAllergies([a, a], false, Now));

        var mango = PatientAllergy.Create("other", AllergySeverity.Mild, "Mango", 0);
        var dust = PatientAllergy.Create("other", AllergySeverity.Mild, "Chalk dust", 1);
        patient.SetAllergies([mango, dust], false, Now);
        Assert.Equal(2, patient.Allergies.Count);
    }

    [Theory]
    [InlineData("unicorn", null)]
    [InlineData("other", null)]
    [InlineData("other", "   ")]
    [InlineData(null, null)]
    public void Allergies_must_be_coded_or_described(string? code, string? description) =>
        Assert.Throws<ValidationException>(() => PatientAllergy.Create(code, AllergySeverity.Unknown, description, 0));

    [Fact]
    public void An_empty_emergency_contact_means_none_and_a_partial_one_is_an_error()
    {
        Assert.Null(EmergencyContact.Create(null, null, null));
        Assert.Null(EmergencyContact.Create(" ", "Wife", ""));
        Assert.Throws<ValidationException>(() => EmergencyContact.Create("Sana", null, "03001234567"));
        Assert.Throws<ValidationException>(() => EmergencyContact.Create("Sana", "Wife", "12"));
        Assert.Equal("+923001234567", EmergencyContact.Create("Sana", "Wife", "0300-1234567")!.Phone);
    }

    [Fact]
    public void A_record_linked_to_one_account_cannot_be_taken_by_another()
    {
        var patient = Patient.Create("MRN-000003", null, false, "Walk In", Phone, new DateOnly(1970, 1, 1), Sex.Female, Now);
        var first = Guid.CreateVersion7();
        patient.LinkToAccount(first, true, Now);
        patient.LinkToAccount(first, true, Now); // the same account again is harmless
        Assert.Throws<ConflictException>(() => patient.LinkToAccount(Guid.CreateVersion7(), true, Now));
    }

    [Theory]
    [InlineData("42101-1234567-1", "4210112345671")]
    [InlineData("4210112345671", "4210112345671")]
    [InlineData(" 42101-1234567-1 ", "4210112345671")]
    public void National_ids_accept_the_usual_formats(string input, string expected) =>
        Assert.Equal(expected, NationalId.NormalizeCnic(input));

    [Theory]
    [InlineData("42101-123456-1")]
    [InlineData("421011234567")]
    [InlineData("42101 1234567 1")]
    [InlineData("ABCDE-1234567-1")]
    [InlineData("")]
    public void Malformed_national_ids_are_refused(string input) =>
        Assert.Throws<ValidationException>(() => NationalId.NormalizeCnic(input));

    [Theory]
    [InlineData("ali@example.com", true)]
    [InlineData("a.b+tag@sub.example.pk", true)]
    [InlineData("ali@example", false)]
    [InlineData("@example.com", false)]
    [InlineData("ali@.com", false)]
    [InlineData("ali@example.com.", false)]
    public void Email_is_checked(string email, bool valid)
    {
        var patient = NewPatient();
        void Act() => patient.UpdateDetails("Ali", Phone, email, new DateOnly(1990, 1, 1), Sex.Male, null, Now);
        if (valid) Act();
        else Assert.Throws<ValidationException>(Act);
    }
}
