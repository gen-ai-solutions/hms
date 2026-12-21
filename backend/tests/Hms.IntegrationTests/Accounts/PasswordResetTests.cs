using System.Net;
using Hms.IntegrationTests.Infrastructure;
using Npgsql;

namespace Hms.IntegrationTests.Accounts;

[Collection(ApiTestGroup.Name)]
public sealed class PasswordResetTests(ApiFixture api)
{
    internal const string NewPassword = "my-new-password-2";

    [Fact]
    public async Task Forgotten_password_is_reset_with_the_code_and_old_sessions_end()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (oldSession, phone, _) = await world.RegisterPatientAsync();
        using var client = api.NewClient();

        var request = await client.PostJsonAsync($"{world.Base}/auth/forgot-password", new { phone });
        Assert.Equal(HttpStatusCode.Accepted, request.StatusCode);
        var code = Assert.Single(api.Factory.ResetCodes.For(world.Id, HospitalWorld.E164(phone)));

        var reset = await client.PostJsonAsync($"{world.Base}/auth/reset-password", new { phone, code, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await oldSession.GetAsync($"{world.Base}/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await world.LoginAsync(client, phone, HospitalWorld.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await world.LoginAsync(client, phone, NewPassword)).StatusCode);

        // A code works once.
        var again = await client.PostJsonAsync($"{world.Base}/auth/reset-password", new { phone, code, newPassword = "another-password-3" });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task Unknown_numbers_get_the_same_answer_and_no_code()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var client = api.NewClient();
        var phone = HospitalWorld.NewPhone();

        var response = await client.PostJsonAsync($"{world.Base}/auth/forgot-password", new { phone });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Empty(api.Factory.ResetCodes.For(world.Id, HospitalWorld.E164(phone)));
    }

    [Fact]
    public async Task Five_wrong_codes_burn_the_code()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, phone, _) = await world.RegisterPatientAsync();
        using var client = api.NewClient();
        await client.PostJsonAsync($"{world.Base}/auth/forgot-password", new { phone });
        var code = Assert.Single(api.Factory.ResetCodes.For(world.Id, HospitalWorld.E164(phone)));
        var wrong = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < 5; i++)
        {
            var attempt = await client.PostJsonAsync($"{world.Base}/auth/reset-password", new { phone, code = wrong, newPassword = NewPassword });
            Assert.Equal(HttpStatusCode.BadRequest, attempt.StatusCode);
        }

        var right = await client.PostJsonAsync($"{world.Base}/auth/reset-password", new { phone, code, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.BadRequest, right.StatusCode);
    }

    [Fact]
    public async Task An_expired_code_is_refused()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, phone, _) = await world.RegisterPatientAsync();
        using var client = api.NewClient();
        await client.PostJsonAsync($"{world.Base}/auth/forgot-password", new { phone });
        var code = Assert.Single(api.Factory.ResetCodes.For(world.Id, HospitalWorld.E164(phone)));

        await using (var connection = new NpgsqlConnection(api.Database.OwnerConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE password_reset_codes SET expires_at = now() - interval '1 minute' WHERE hospital_id = @h";
            command.Parameters.AddWithValue("h", world.Id);
            await command.ExecuteNonQueryAsync();
        }

        var reset = await client.PostJsonAsync($"{world.Base}/auth/reset-password", new { phone, code, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await world.LoginAsync(client, phone, HospitalWorld.Password)).StatusCode);
    }

    [Fact]
    public async Task At_most_three_codes_an_hour_and_only_the_newest_works()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, phone, _) = await world.RegisterPatientAsync();
        using var client = api.NewClient();
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await client.PostJsonAsync($"{world.Base}/auth/forgot-password", new { phone })).StatusCode);
        }

        var codes = api.Factory.ResetCodes.For(world.Id, HospitalWorld.E164(phone));
        Assert.Equal(3, codes.Count);
        if (codes[0] != codes[2])
        {
            var old = await client.PostJsonAsync($"{world.Base}/auth/reset-password", new { phone, code = codes[0], newPassword = NewPassword });
            Assert.Equal(HttpStatusCode.BadRequest, old.StatusCode);
        }
    }

    [Fact]
    public async Task Resetting_also_clears_a_lockout()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, phone, _) = await world.RegisterPatientAsync();
        using var client = api.NewClient();
        for (var i = 0; i < 5; i++)
        {
            await world.LoginAsync(client, phone, "wrong-password-x");
        }

        await client.PostJsonAsync($"{world.Base}/auth/forgot-password", new { phone });
        var code = Assert.Single(api.Factory.ResetCodes.For(world.Id, HospitalWorld.E164(phone)));
        await client.PostJsonAsync($"{world.Base}/auth/reset-password", new { phone, code, newPassword = NewPassword });

        Assert.Equal(HttpStatusCode.OK, (await world.LoginAsync(client, phone, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task The_new_password_must_meet_the_rules()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, phone, _) = await world.RegisterPatientAsync();
        using var client = api.NewClient();
        await client.PostJsonAsync($"{world.Base}/auth/forgot-password", new { phone });
        var code = Assert.Single(api.Factory.ResetCodes.For(world.Id, HospitalWorld.E164(phone)));

        var weak = await client.PostJsonAsync($"{world.Base}/auth/reset-password", new { phone, code, newPassword = "12345678" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.True((await weak.JsonAsync()).GetProperty("errors").TryGetProperty("newPassword", out _));

        // The code was not used up by the weak attempt.
        var good = await client.PostJsonAsync($"{world.Base}/auth/reset-password", new { phone, code, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, good.StatusCode);
    }
}
