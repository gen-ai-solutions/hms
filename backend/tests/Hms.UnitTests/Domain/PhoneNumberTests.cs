using Hms.Domain.Common;

namespace Hms.UnitTests.Domain;

public sealed class PhoneNumberTests
{
    [Theory]
    [InlineData("03001234567", "+923001234567")]
    [InlineData("0300 1234567", "+923001234567")]
    [InlineData("0300-1234567", "+923001234567")]
    [InlineData("3001234567", "+923001234567")]
    [InlineData("923001234567", "+923001234567")]
    [InlineData("+92 300 1234567", "+923001234567")]
    [InlineData("00923001234567", "+923001234567")]
    [InlineData("(0300) 123.4567", "+923001234567")]
    [InlineData("+44 20 7946 0958", "+442079460958")]
    [InlineData("+971501234567", "+971501234567")]
    public void Accepts_common_ways_of_writing_a_number(string input, string expected)
    {
        Assert.True(PhoneNumber.TryParse(input, out var phone));
        Assert.Equal(expected, phone!.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0300123456")]       // one digit short
    [InlineData("030012345678")]     // one digit long
    [InlineData("0300-12345ab")]     // letters
    [InlineData("+0123456789")]      // country code cannot start with 0
    [InlineData("+1234")]            // too short
    [InlineData("+1234567890123456")] // too long for E.164
    [InlineData("+9230012345678")]   // Pakistani number too long
    public void Rejects_invalid_numbers(string? input)
    {
        Assert.False(PhoneNumber.TryParse(input, out _));
        Assert.Throws<ValidationException>(() => PhoneNumber.Parse(input));
    }

    [Fact]
    public void Different_spellings_of_one_number_are_equal()
    {
        Assert.Equal(PhoneNumber.Parse("0300 1234567"), PhoneNumber.Parse("+923001234567"));
    }

    [Fact]
    public void Login_numbers_in_Pakistan_must_be_mobiles()
    {
        Assert.True(PhoneNumber.ParseMobile("03001234567").IsPakistaniMobile);
        // Karachi landline: valid as a contact number, not as a login.
        Assert.NotNull(PhoneNumber.Parse("+92 21 34567890"));
        var error = Assert.Throws<ValidationException>(() => PhoneNumber.ParseMobile("+92 21 34567890"));
        Assert.Contains("phone", error.Errors.Keys);
    }

    [Fact]
    public void Foreign_mobiles_are_accepted_for_login()
    {
        Assert.Equal("+971501234567", PhoneNumber.ParseMobile("+971 50 123 4567").Value);
    }
}
