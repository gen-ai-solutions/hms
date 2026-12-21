using System.Net;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Accounts;

/// <summary>Every role against every protected area: what the plan says each role may and may not do.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class RoleAccessTests(ApiFixture api)
{
    [Fact]
    public async Task Each_role_reaches_only_its_own_areas()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, _, _) = await world.SignedInStaffAsync("Doctor");
        var (manager, _, _) = await world.SignedInStaffAsync("Manager");
        var (patient, _, _) = await world.RegisterPatientAsync();
        using var anonymous = api.NewClient();
        using var owner = await api.PlatformOwnerAsync();

        var areas = new (string Url, string[] Allowed)[]
        {
            ($"{world.Base}/staff", ["management"]),
            ($"{world.Base}/audit", ["management"]),
            ($"{world.Base}/me/patients", ["patient"]),
            ($"{world.Base}/auth/me", ["management", "doctor", "manager", "patient"]),
            ($"/api/v1/platform/hospitals", ["owner"]),
            ($"{world.Base}/reports/today", ["management", "manager"]),
            ($"{world.Base}/reports/overview", ["management", "manager"]),
            ($"/api/v1/platform/reports/overview", ["owner"]),
        };
        var clients = new Dictionary<string, HttpClient>
        {
            ["management"] = world.Management,
            ["doctor"] = doctor,
            ["manager"] = manager,
            ["patient"] = patient,
            ["anonymous"] = anonymous,
            ["owner"] = owner,
        };

        foreach (var (url, allowed) in areas)
        {
            foreach (var (role, client) in clients)
            {
                var response = await client.GetAsync(url);
                var expected = allowed.Contains(role)
                    ? HttpStatusCode.OK
                    : role == "anonymous" ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden;
                Assert.True(expected == response.StatusCode, $"{role} GET {url}: expected {expected}, got {response.StatusCode}");
            }
        }
    }

    [Fact]
    public async Task Public_hospital_pages_need_no_login()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var anonymous = api.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync(world.Base)).StatusCode);
        var allergens = await (await anonymous.GetAsync($"{world.Base}/allergens")).JsonAsync();
        Assert.Contains(allergens.EnumerateArray(), a => a.GetProperty("code").GetString() == "penicillins");
        var rules = await (await anonymous.GetAsync($"{world.Base}/booking-rules")).JsonAsync();
        Assert.Equal(120, rules.GetProperty("cancellationCutoffMinutes").GetInt32());
    }
}
