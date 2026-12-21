using System.Net;
using Hms.Application.Identity;
using Hms.Domain.Common;
using Hms.Domain.Identity;
using Hms.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Hms.IntegrationTests.Platform;

[Collection(ApiTestGroup.Name)]
public sealed class PlatformAuthTests(ApiFixture api)
{
    private static object Credentials(string phone, string password) => new { phone, password };

    [Fact]
    public async Task Owner_can_log_in_and_read_their_profile()
    {
        using var client = api.NewClient();

        var login = await client.PostJsonAsync("/api/v1/platform/auth/login",
            Credentials(HmsApiFactory.PlatformOwnerPhone, HmsApiFactory.PlatformOwnerPassword));
        var me = await client.GetAsync(new Uri("/api/v1/platform/auth/me", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Contains(login.Headers.GetValues("Set-Cookie"), c => c.StartsWith("hms_session=", StringComparison.Ordinal)
            && c.Contains("httponly", StringComparison.OrdinalIgnoreCase) && c.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase));
        var body = await me.JsonAsync();
        Assert.Equal("PlatformOwner", body.GetProperty("role").GetString());
        Assert.Equal("+923000000000", body.GetProperty("phone").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("hospital").ValueKind);
    }

    [Theory]
    [InlineData("+92 300 0000000")]
    [InlineData("923000000000")]
    [InlineData("0300-0000000")]
    public async Task Any_spelling_of_the_phone_number_logs_in(string phone)
    {
        using var client = api.NewClient();
        var login = await client.PostJsonAsync("/api/v1/platform/auth/login", Credentials(phone, HmsApiFactory.PlatformOwnerPassword));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Theory]
    [InlineData(HmsApiFactory.PlatformOwnerPhone, "wrong-password")]
    [InlineData("03119999999", HmsApiFactory.PlatformOwnerPassword)]
    [InlineData("not a phone", "whatever")]
    public async Task Wrong_credentials_get_one_generic_answer(string phone, string password)
    {
        using var client = api.NewClient();
        var login = await client.PostJsonAsync("/api/v1/platform/auth/login", Credentials(phone, password));

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal("invalid_credentials", await login.ProblemCodeAsync());
    }

    [Fact]
    public async Task Logging_in_on_several_devices_at_once_works()
    {
        var phone = await CreateExtraOwnerAsync("parallel-login-2026", mustChange: false);
        var logins = Enumerable.Range(0, 6).Select(async _ =>
        {
            using var client = api.NewClient();
            return await client.PostJsonAsync("/api/v1/platform/auth/login", Credentials(phone, "parallel-login-2026"));
        });

        var results = await Task.WhenAll(logins);

        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }

    [Fact]
    public async Task Endpoints_need_a_login()
    {
        using var client = api.NewClient();

        var me = await client.GetAsync(new Uri("/api/v1/platform/auth/me", UriKind.Relative));
        var hospitals = await client.GetAsync(new Uri("/api/v1/platform/hospitals", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, hospitals.StatusCode);
        Assert.Equal("not_authenticated", await hospitals.ProblemCodeAsync());
    }

    [Fact]
    public async Task Logout_ends_the_session_on_the_server()
    {
        // A client without a cookie jar, so we can hold on to the raw cookie like an attacker who copied it.
        using var client = api.Factory.CreateClient(new() { HandleCookies = false });
        var login = await client.PostJsonAsync("/api/v1/platform/auth/login",
            Credentials(HmsApiFactory.PlatformOwnerPhone, HmsApiFactory.PlatformOwnerPassword));
        var cookie = login.Headers.GetValues("Set-Cookie").First().Split(';')[0];

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/platform/auth/logout");
        logoutRequest.Headers.Add("Cookie", cookie);
        var logout = await client.SendAsync(logoutRequest);

        using var replayRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/platform/auth/me");
        replayRequest.Headers.Add("Cookie", cookie);
        var replay = await client.SendAsync(replayRequest);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        var phone = await CreateExtraOwnerAsync("lockout-test-2026", mustChange: false);
        using var client = api.NewClient();

        for (var i = 0; i < 5; i++)
        {
            await client.PostJsonAsync("/api/v1/platform/auth/login", Credentials(phone, "wrong-password"));
        }

        // Even the right password is refused while locked.
        var login = await client.PostJsonAsync("/api/v1/platform/auth/login", Credentials(phone, "lockout-test-2026"));
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("locked_out", await login.ProblemCodeAsync());
    }

    [Fact]
    public async Task Temporary_password_must_be_changed_before_anything_else()
    {
        var phone = await CreateExtraOwnerAsync("temporary-pass-2026", mustChange: true);
        using var client = api.NewClient();
        await client.PostJsonAsync("/api/v1/platform/auth/login", Credentials(phone, "temporary-pass-2026"));

        var blocked = await client.GetAsync(new Uri("/api/v1/platform/hospitals", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("password_change_required", await blocked.ProblemCodeAsync());

        var wrongCurrent = await client.PostJsonAsync("/api/v1/platform/auth/change-password",
            new { currentPassword = "nope-nope-nope", newPassword = "a-much-better-one-9" });
        Assert.Equal(HttpStatusCode.BadRequest, wrongCurrent.StatusCode);
        Assert.True((await wrongCurrent.JsonAsync()).GetProperty("errors").TryGetProperty("currentPassword", out _));

        var tooCommon = await client.PostJsonAsync("/api/v1/platform/auth/change-password",
            new { currentPassword = "temporary-pass-2026", newPassword = "password123" });
        Assert.Equal(HttpStatusCode.BadRequest, tooCommon.StatusCode);

        var changed = await client.PostJsonAsync("/api/v1/platform/auth/change-password",
            new { currentPassword = "temporary-pass-2026", newPassword = "a-much-better-one-9" });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.False((await changed.JsonAsync()).GetProperty("mustChangePassword").GetBoolean());

        var allowed = await client.GetAsync(new Uri("/api/v1/platform/hospitals", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Changing_the_password_logs_out_other_sessions()
    {
        var phone = await CreateExtraOwnerAsync("two-devices-2026", mustChange: false);
        using var laptop = api.NewClient();
        using var phoneBrowser = api.NewClient();
        await laptop.PostJsonAsync("/api/v1/platform/auth/login", Credentials(phone, "two-devices-2026"));
        await phoneBrowser.PostJsonAsync("/api/v1/platform/auth/login", Credentials(phone, "two-devices-2026"));

        await laptop.PostJsonAsync("/api/v1/platform/auth/change-password",
            new { currentPassword = "two-devices-2026", newPassword = "new-strong-pass-77" });

        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync(new Uri("/api/v1/platform/auth/me", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phoneBrowser.GetAsync(new Uri("/api/v1/platform/auth/me", UriKind.Relative))).StatusCode);
    }

    /// <summary>A second platform owner, so lockout and password tests don't disturb the shared one.</summary>
    private async Task<string> CreateExtraOwnerAsync(string password, bool mustChange)
    {
        var phone = $"0333{Random.Shared.Next(1000000, 9999999)}";
        await api.InScopeAsync(t => t.UsePlatform(), async (_, services) =>
        {
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var user = ApplicationUser.Create(null, UserRole.PlatformOwner, PhoneNumber.ParseMobile(phone), "Second Owner", DateTimeOffset.UtcNow);
            user.MustChangePassword = mustChange;
            var result = await users.CreateAsync(user, password);
            Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        });
        return phone;
    }
}
