using System.Net;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Security;

[Collection(ApiTestGroup.Name)]
public sealed class TwoStepLoginTests(ApiFixture api)
{
    /// <summary>A manager who has turned on two-step login. Returns their shared key and recovery codes.</summary>
    private static async Task<(HttpClient Client, Guid Id, string Phone, string Key, string[] RecoveryCodes)> WithTwoStepAsync(HospitalWorld world)
    {
        var (client, id, phone) = await world.SignedInStaffAsync("Manager", "Two Step Manager");
        var setup = await (await client.PostJsonAsync($"{world.Base}/auth/two-step/setup")).JsonAsync();
        var key = setup.GetProperty("sharedKey").GetString()!;
        var enabled = await client.PostJsonAsync($"{world.Base}/auth/two-step/enable", new { code = Totp.Now(key) });
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        var codes = (await enabled.JsonAsync()).GetProperty("codes").EnumerateArray().Select(c => c.GetString()!).ToArray();
        return (client, id, phone, key, codes);
    }

    private static async Task<string> ChallengeAsync(HospitalWorld world, HttpClient client, string phone)
    {
        var login = await world.LoginAsync(client, phone, HospitalWorld.Password);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.JsonAsync();
        Assert.True(body.GetProperty("twoStepRequired").GetBoolean());
        return body.GetProperty("challenge").GetString()!;
    }

    private static Task<HttpResponseMessage> SecondStepAsync(HospitalWorld world, HttpClient client, string challenge, string code) =>
        client.PostJsonAsync($"{world.Base}/auth/login/two-step", new { challenge, code });

    [Fact]
    public async Task Turning_it_on_needs_a_working_code_and_logs_out_other_devices()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, _, phone) = await world.SignedInStaffAsync("Doctor", "Dr Two Step");
        var otherDevice = world.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await world.LoginAsync(otherDevice, phone, HospitalWorld.Password)).StatusCode);

        var setup = await (await client.PostJsonAsync($"{world.Base}/auth/two-step/setup")).JsonAsync();
        var key = setup.GetProperty("sharedKey").GetString()!;
        var uri = setup.GetProperty("authenticatorUri").GetString()!;
        // The app lists the account under the hospital's name and the person's number.
        Assert.StartsWith("otpauth://totp/HMS%20", uri, StringComparison.Ordinal);
        Assert.Contains($"{Uri.EscapeDataString(HospitalWorld.E164(phone))}?secret=", uri, StringComparison.Ordinal);
        Assert.Contains("&issuer=HMS%20", uri, StringComparison.Ordinal);

        var wrong = await client.PostJsonAsync($"{world.Base}/auth/two-step/enable", new { code = "000000" == Totp.Now(key) ? "111111" : "000000" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        var status = await (await client.GetAsync($"{world.Base}/auth/two-step")).JsonAsync();
        Assert.False(status.GetProperty("enabled").GetBoolean());

        // Codes can be typed with a space in the middle, as apps show them.
        var code = Totp.Now(key);
        var enabled = await client.PostJsonAsync($"{world.Base}/auth/two-step/enable", new { code = $"{code[..3]} {code[3..]}" });
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        var codes = (await enabled.JsonAsync()).GetProperty("codes").EnumerateArray().Select(c => c.GetString()!).ToList();
        Assert.Equal(10, codes.Count);
        Assert.All(codes, c => Assert.Matches("^[A-Z0-9]{5}-[A-Z0-9]{5}$", c));

        status = await (await client.GetAsync($"{world.Base}/auth/two-step")).JsonAsync();
        Assert.Equal((true, 10), (status.GetProperty("enabled").GetBoolean(), status.GetProperty("recoveryCodesLeft").GetInt32()));
        Assert.True((await (await client.GetAsync($"{world.Base}/auth/me")).JsonAsync()).GetProperty("twoStepEnabled").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await otherDevice.GetAsync($"{world.Base}/auth/me")).StatusCode);

        Assert.Equal("two_step_already_on", await (await client.PostJsonAsync($"{world.Base}/auth/two-step/setup")).ProblemCodeAsync());

        var log = await (await world.Management.GetAsync($"{world.Base}/audit?action=TwoStepEnabled")).JsonAsync();
        Assert.Single(log.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task A_correct_password_alone_signs_nobody_in_and_each_code_works_once()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, _, phone, key, _) = await WithTwoStepAsync(world);

        var browser = world.NewClient();
        var challenge = await ChallengeAsync(world, browser, phone);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync($"{world.Base}/auth/me")).StatusCode);

        var wrong = await SecondStepAsync(world, browser, challenge, "12345");
        Assert.Equal("invalid_code", await wrong.ProblemCodeAsync());

        // The code used to turn two-step on was remembered, so the first fresh code is the next step's.
        var next = Totp.Code(key, DateTimeOffset.UtcNow.AddSeconds(30));
        var signedIn = await SecondStepAsync(world, browser, challenge, next);
        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        Assert.Equal("Two Step Manager", (await signedIn.JsonAsync()).GetProperty("fullName").GetString());
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync($"{world.Base}/auth/me")).StatusCode);

        // Someone who saw that code cannot use it again.
        var replay = await SecondStepAsync(world, world.NewClient(), await ChallengeAsync(world, world.NewClient(), phone), next);
        Assert.Equal("invalid_code", await replay.ProblemCodeAsync());
    }

    [Fact]
    public async Task Recovery_codes_work_once_however_they_are_typed()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, _, phone, _, codes) = await WithTwoStepAsync(world);

        var typed = codes[0].Replace("-", " ", StringComparison.Ordinal).ToLowerInvariant();
        var browser = world.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await SecondStepAsync(world, browser, await ChallengeAsync(world, browser, phone), typed)).StatusCode);
        var again = world.NewClient();
        Assert.Equal("invalid_code", await (await SecondStepAsync(world, again, await ChallengeAsync(world, again, phone), codes[0])).ProblemCodeAsync());
        Assert.Equal(9, (await (await client.GetAsync($"{world.Base}/auth/two-step")).JsonAsync()).GetProperty("recoveryCodesLeft").GetInt32());

        var log = await (await world.Management.GetAsync($"{world.Base}/audit?action=Login")).JsonAsync();
        Assert.Contains(log.GetProperty("items").EnumerateArray(), e => e.GetRawText().Contains("recovery", StringComparison.Ordinal));

        // New codes need the password and replace the old ones.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync($"{world.Base}/auth/two-step/recovery-codes", new { password = "not-my-password" })).StatusCode);
        var renewed = await (await client.PostJsonAsync($"{world.Base}/auth/two-step/recovery-codes", new { password = HospitalWorld.Password })).JsonAsync();
        Assert.Equal(10, renewed.GetProperty("codes").GetArrayLength());
        var third = world.NewClient();
        Assert.Equal("invalid_code", await (await SecondStepAsync(world, third, await ChallengeAsync(world, third, phone), codes[1])).ProblemCodeAsync());
    }

    [Fact]
    public async Task A_challenge_is_bound_to_its_hospital_its_account_state_and_five_tries()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var other = await HospitalWorld.CreateAsync(api);
        var (client, _, phone, key, _) = await WithTwoStepAsync(world);
        var browser = world.NewClient();

        Assert.Equal("two_step_expired", await (await SecondStepAsync(world, browser, "not-a-challenge", "123456")).ProblemCodeAsync());

        var challenge = await ChallengeAsync(world, browser, phone);
        var elsewhere = await other.NewClient().PostJsonAsync($"{other.Base}/auth/login/two-step", new { challenge, code = Totp.Now(key) });
        Assert.Equal("two_step_expired", await elsewhere.ProblemCodeAsync());
        var platform = await browser.PostJsonAsync("/api/v1/platform/auth/login/two-step", new { challenge, code = Totp.Now(key) });
        Assert.Equal("two_step_expired", await platform.ProblemCodeAsync());

        // Changing the password retires challenges issued before it.
        var stale = await ChallengeAsync(world, browser, phone);
        Assert.Equal(HttpStatusCode.OK, (await client.PostJsonAsync($"{world.Base}/auth/change-password",
            new { currentPassword = HospitalWorld.Password, newPassword = "a brand new passphrase 2027" })).StatusCode);
        Assert.Equal("two_step_expired", await (await SecondStepAsync(world, browser, stale, Totp.Now(key))).ProblemCodeAsync());

        // Wrong codes count toward the same lockout as wrong passwords.
        var fresh = (await (await world.LoginAsync(browser, phone, "a brand new passphrase 2027")).JsonAsync()).GetProperty("challenge").GetString()!;
        HttpResponseMessage last = null!;
        for (var i = 0; i < 5; i++)
        {
            last = await SecondStepAsync(world, browser, fresh, "999999" == Totp.Now(key) ? "888888" : "999999");
        }

        Assert.Equal("invalid_code", await last.ProblemCodeAsync());
        Assert.Equal("locked_out", await (await SecondStepAsync(world, browser, fresh, Totp.Now(key))).ProblemCodeAsync());
    }

    [Fact]
    public async Task It_is_turned_off_with_the_password_or_by_management_for_a_lost_phone()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (client, id, phone, _, _) = await WithTwoStepAsync(world);

        // Management sees who uses it, and resets it for someone who lost their phone.
        var staff = await (await world.Management.GetAsync($"{world.Base}/staff/{id}")).JsonAsync();
        Assert.True(staff.GetProperty("twoStepEnabled").GetBoolean());
        Assert.Equal("use_own_two_step", await (await world.Management.PostJsonAsync($"{world.Base}/staff/{world.ManagementId}/reset-two-step")).ProblemCodeAsync());
        var reset = await world.Management.PostJsonAsync($"{world.Base}/staff/{id}/reset-two-step");
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.False((await reset.JsonAsync()).GetProperty("twoStepEnabled").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"{world.Base}/auth/me")).StatusCode);
        Assert.Equal("two_step_off", await (await world.Management.PostJsonAsync($"{world.Base}/staff/{id}/reset-two-step")).ProblemCodeAsync());

        var back = world.NewClient();
        var login = await (await world.LoginAsync(back, phone, HospitalWorld.Password)).JsonAsync();
        Assert.False(login.TryGetProperty("twoStepRequired", out _));
        Assert.False(login.GetProperty("twoStepEnabled").GetBoolean());

        // Turning it off yourself needs your password.
        var (own, _, _, _, _) = await WithTwoStepAsync(world);
        Assert.Equal(HttpStatusCode.BadRequest, (await own.PostJsonAsync($"{world.Base}/auth/two-step/disable", new { password = "wrong" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await own.PostJsonAsync($"{world.Base}/auth/two-step/disable", new { password = HospitalWorld.Password })).StatusCode);
        Assert.False((await (await own.GetAsync($"{world.Base}/auth/two-step")).JsonAsync()).GetProperty("enabled").GetBoolean());
    }

    [Fact]
    public async Task A_patient_who_lost_their_phone_gets_a_new_password_at_the_desk_and_two_step_goes_off()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (patient, phone, _) = await world.RegisterPatientAsync("Two Step Patient");
        var key = (await (await patient.PostJsonAsync($"{world.Base}/auth/two-step/setup")).JsonAsync()).GetProperty("sharedKey").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await patient.PostJsonAsync($"{world.Base}/auth/two-step/enable", new { code = Totp.Now(key) })).StatusCode);
        var patientId = await world.MyPatientIdAsync(patient);

        var reset = await (await world.Management.PostJsonAsync($"{world.Base}/desk/patients/{patientId}/reset-password")).JsonAsync();
        var temporary = reset.GetProperty("temporaryPassword").GetString()!;
        var login = await (await world.LoginAsync(world.NewClient(), phone, temporary)).JsonAsync();
        Assert.False(login.TryGetProperty("twoStepRequired", out _));
        Assert.False(login.GetProperty("twoStepEnabled").GetBoolean());
        var log = await (await world.Management.GetAsync($"{world.Base}/audit?action=TwoStepDisabled")).JsonAsync();
        Assert.Contains("desk", Assert.Single(log.GetProperty("items").EnumerateArray()).GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_platform_owner_has_the_same_settings()
    {
        using var owner = await api.PlatformOwnerAsync();
        var status = await owner.GetAsync("/api/v1/platform/auth/two-step");
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        Assert.False((await status.JsonAsync()).GetProperty("enabled").GetBoolean());
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.NewClient().GetAsync("/api/v1/platform/auth/two-step")).StatusCode);
    }
}
