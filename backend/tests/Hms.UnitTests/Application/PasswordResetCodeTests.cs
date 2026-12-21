using Hms.Application.Accounts;

namespace Hms.UnitTests.Application;

public sealed class PasswordResetCodeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_code_is_six_digits_stored_only_as_a_hash_and_works_once()
    {
        var (entity, code) = PasswordResetCode.Issue(Guid.CreateVersion7(), Now);

        Assert.Matches("^[0-9]{6}$", code);
        Assert.DoesNotContain(code, entity.CodeHash, StringComparison.Ordinal);
        Assert.True(entity.TryUse(code, Now.AddMinutes(1)));
        Assert.False(entity.TryUse(code, Now.AddMinutes(2)));
    }

    [Fact]
    public void A_code_expires_after_fifteen_minutes()
    {
        var (entity, code) = PasswordResetCode.Issue(Guid.CreateVersion7(), Now);
        Assert.False(entity.TryUse(code, Now + PasswordResetCode.ValidFor));
    }

    [Fact]
    public void Five_wrong_guesses_burn_the_code()
    {
        var (entity, code) = PasswordResetCode.Issue(Guid.CreateVersion7(), Now);
        var wrong = code == "123456" ? "654321" : "123456";
        for (var i = 0; i < PasswordResetCode.MaxAttempts; i++)
        {
            Assert.False(entity.TryUse(wrong, Now));
        }

        Assert.False(entity.TryUse(code, Now));
    }

    [Fact]
    public void Missing_or_badly_written_codes_never_match()
    {
        var (other, _) = PasswordResetCode.Issue(Guid.CreateVersion7(), Now);
        Assert.False(other.TryUse(null, Now));
        Assert.False(other.TryUse("12 34 56", Now));
    }
}
