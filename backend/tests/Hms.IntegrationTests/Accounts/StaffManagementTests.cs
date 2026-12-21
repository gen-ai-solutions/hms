using System.Net;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Accounts;

[Collection(ApiTestGroup.Name)]
public sealed class StaffManagementTests(ApiFixture api)
{
    [Fact]
    public async Task New_staff_must_change_the_temporary_password_before_doing_anything()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, phone, temporary) = await world.CreateStaffAsync("Doctor", "Dr Sara Ahmed");
        using var client = api.NewClient();

        var login = await world.LoginAsync(client, phone, temporary);
        Assert.True((await login.JsonAsync()).GetProperty("mustChangePassword").GetBoolean());

        var blocked = await client.GetAsync($"{world.Base}/staff");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("password_change_required", await blocked.ProblemCodeAsync());

        var change = await client.PostJsonAsync($"{world.Base}/auth/change-password",
            new { currentPassword = temporary, newPassword = HospitalWorld.Password });
        Assert.False((await change.JsonAsync()).GetProperty("mustChangePassword").GetBoolean());
    }

    [Fact]
    public async Task Temporary_passwords_are_readable_and_different_each_time()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var first = (await world.CreateStaffAsync("Manager")).Temporary;
        var second = (await world.CreateStaffAsync("Manager")).Temporary;
        Assert.NotEqual(first, second);
        Assert.Matches("^[a-z]+-[0-9]{4}-[a-z]+$", first);
    }

    [Fact]
    public async Task Staff_list_filters_by_role_status_and_search()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        await world.CreateStaffAsync("Doctor", "Dr Imran Qureshi");
        await world.CreateStaffAsync("Doctor", "Dr Hina Baig");
        var (managerId, managerPhone, _) = await world.CreateStaffAsync("Manager", "Bilal Desk");
        await world.Management.PostJsonAsync($"{world.Base}/staff/{managerId}/disable");

        var doctors = await (await world.Management.GetAsync($"{world.Base}/staff?role=Doctor")).JsonAsync();
        Assert.Equal(2, doctors.GetProperty("totalCount").GetInt32());

        var inactive = await (await world.Management.GetAsync($"{world.Base}/staff?active=false")).JsonAsync();
        Assert.Equal("Bilal Desk", Assert.Single(inactive.GetProperty("items").EnumerateArray()).GetProperty("fullName").GetString());

        var byName = await (await world.Management.GetAsync($"{world.Base}/staff?search=hina")).JsonAsync();
        Assert.Equal(1, byName.GetProperty("totalCount").GetInt32());

        var byPhone = await (await world.Management.GetAsync($"{world.Base}/staff?search={managerPhone[^6..]}")).JsonAsync();
        Assert.Equal(1, byPhone.GetProperty("totalCount").GetInt32());

        // Patients never appear in the staff list.
        await world.RegisterPatientAsync();
        var all = await (await world.Management.GetAsync($"{world.Base}/staff")).JsonAsync();
        Assert.Equal(4, all.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task A_disabled_account_is_logged_out_and_cannot_log_in_until_enabled()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, doctorId, phone) = await world.SignedInStaffAsync("Doctor");

        await world.Management.PostJsonAsync($"{world.Base}/staff/{doctorId}/disable");

        Assert.Equal(HttpStatusCode.Unauthorized, (await doctor.GetAsync($"{world.Base}/auth/me")).StatusCode);
        var login = await world.LoginAsync(doctor, phone, HospitalWorld.Password);
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("account_disabled", await login.ProblemCodeAsync());

        await world.Management.PostJsonAsync($"{world.Base}/staff/{doctorId}/enable");
        Assert.Equal(HttpStatusCode.OK, (await world.LoginAsync(doctor, phone, HospitalWorld.Password)).StatusCode);
    }

    [Fact]
    public async Task Management_cannot_disable_itself_or_change_its_own_role()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        await world.CreateStaffAsync("Management", "Second Manager"); // so "last management" is not the reason

        var disable = await world.Management.PostJsonAsync($"{world.Base}/staff/{world.ManagementId}/disable");
        Assert.Equal("cannot_disable_self", await disable.ProblemCodeAsync());

        var demote = await world.Management.PutJsonAsync($"{world.Base}/staff/{world.ManagementId}",
            new { fullName = "Mona Management", role = "Doctor" });
        Assert.Equal("cannot_change_own_role", await demote.ProblemCodeAsync());
    }

    [Fact]
    public async Task The_last_active_management_account_is_protected()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (other, otherId, _) = await world.SignedInStaffAsync("Management", "Other Manager");
        var (third, _, _) = await world.SignedInStaffAsync("Doctor");

        // With two, one may be demoted.
        var demote = await other.PutJsonAsync($"{world.Base}/staff/{world.ManagementId}", new { fullName = "Mona", role = "Manager" });
        Assert.Equal(HttpStatusCode.OK, demote.StatusCode);

        // Now "other" is the only one, and nobody else can remove its management role.
        Assert.Equal(HttpStatusCode.Forbidden, (await third.PostJsonAsync($"{world.Base}/staff/{otherId}/disable")).StatusCode);
        var self = await other.PostJsonAsync($"{world.Base}/staff/{otherId}/disable");
        Assert.Equal("cannot_disable_self", await self.ProblemCodeAsync());
    }

    [Fact]
    public async Task Changing_a_role_logs_the_person_out_so_the_new_role_applies()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (manager, managerId, phone) = await world.SignedInStaffAsync("Manager");

        var change = await world.Management.PutJsonAsync($"{world.Base}/staff/{managerId}", new { fullName = "Now A Doctor", role = "Doctor" });
        Assert.Equal("Doctor", (await change.JsonAsync()).GetProperty("role").GetString());

        Assert.Equal(HttpStatusCode.Unauthorized, (await manager.GetAsync($"{world.Base}/auth/me")).StatusCode);
        var me = await (await world.LoginAsync(manager, phone, HospitalWorld.Password)).JsonAsync();
        Assert.Equal("Doctor", me.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Staff_roles_only_and_no_patients_through_the_staff_screens()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var asPatient = await world.Management.PostJsonAsync($"{world.Base}/staff",
            new { fullName = "Not Staff", phone = HospitalWorld.NewPhone(), role = "Patient" });
        Assert.Equal(HttpStatusCode.BadRequest, asPatient.StatusCode);
        var asOwner = await world.Management.PostJsonAsync($"{world.Base}/staff",
            new { fullName = "Not Staff", phone = HospitalWorld.NewPhone(), role = "PlatformOwner" });
        Assert.Equal(HttpStatusCode.BadRequest, asOwner.StatusCode);

        var (patient, _, _) = await world.RegisterPatientAsync();
        var me = await (await patient.GetAsync($"{world.Base}/auth/me")).JsonAsync();
        var asStaff = await world.Management.GetAsync($"{world.Base}/staff/{me.GetProperty("id").GetGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, asStaff.StatusCode);
    }

    [Fact]
    public async Task Reset_password_gives_a_new_temporary_password_and_ends_sessions()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (doctor, doctorId, phone) = await world.SignedInStaffAsync("Doctor");

        var reset = await world.Management.PostJsonAsync($"{world.Base}/staff/{doctorId}/reset-password");
        var body = await reset.JsonAsync();
        var temporary = body.GetProperty("temporaryPassword").GetString()!;
        Assert.True(body.GetProperty("staff").GetProperty("mustChangePassword").GetBoolean());

        Assert.Equal(HttpStatusCode.Unauthorized, (await doctor.GetAsync($"{world.Base}/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await world.LoginAsync(doctor, phone, HospitalWorld.Password)).StatusCode);
        await world.LoginAndChangePasswordAsync(doctor, phone, temporary);
    }

    [Fact]
    public async Task A_phone_number_already_used_in_the_hospital_is_refused()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        var (_, phone, _) = await world.CreateStaffAsync("Doctor");
        var again = await world.Management.PostJsonAsync($"{world.Base}/staff", new { fullName = "Copy", phone, role = "Manager" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("phone_registered", await again.ProblemCodeAsync());
    }

    [Fact]
    public async Task The_plan_limit_on_staff_is_enforced_and_disabled_accounts_free_a_place()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var owner = await api.PlatformOwnerAsync();
        var plan = await owner.PutJsonAsync($"/api/v1/platform/hospitals/{world.Id}/plan",
            new { plan = "Basic", limits = new { maxDoctors = 2, maxStaff = 3, maxMonthlyAppointments = 100 } });
        Assert.Equal(HttpStatusCode.OK, plan.StatusCode);

        var (doctorId, _, _) = await world.CreateStaffAsync("Doctor");
        await world.CreateStaffAsync("Manager");
        var over = await world.Management.PostJsonAsync($"{world.Base}/staff", new { fullName = "Too Many", phone = HospitalWorld.NewPhone(), role = "Doctor" });
        Assert.Equal("staff_limit_reached", await over.ProblemCodeAsync());

        await world.Management.PostJsonAsync($"{world.Base}/staff/{doctorId}/disable");
        await world.CreateStaffAsync("Doctor");
        var enable = await world.Management.PostJsonAsync($"{world.Base}/staff/{doctorId}/enable");
        Assert.Equal("staff_limit_reached", await enable.ProblemCodeAsync());
    }

    [Fact]
    public async Task Platform_owner_cannot_give_a_paused_hospital_accounts()
    {
        using var world = await HospitalWorld.CreateAsync(api);
        using var owner = await api.PlatformOwnerAsync();
        await owner.PostJsonAsync($"/api/v1/platform/hospitals/{world.Id}/pause");
        var response = await owner.PostJsonAsync($"/api/v1/platform/hospitals/{world.Id}/management-accounts",
            new { fullName = "Late Manager", phone = HospitalWorld.NewPhone() });
        Assert.Equal("hospital_not_active", await response.ProblemCodeAsync());

        var list = await (await owner.GetAsync($"/api/v1/platform/hospitals/{world.Id}/management-accounts")).JsonAsync();
        Assert.Equal(1, list.GetArrayLength());
    }
}
