using System.Net;
using System.Text.Json;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Platform;

[Collection(ApiTestGroup.Name)]
public sealed class PlatformHospitalTests(ApiFixture api)
{
    internal static async Task<JsonElement> CreateAsync(HttpClient owner, string slug, string name = "City Hospital", object? extra = null)
    {
        var response = await owner.PostJsonAsync("/api/v1/platform/hospitals", extra ?? new { name, slug });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.JsonAsync();
    }

    [Fact]
    public async Task Owner_creates_a_hospital_with_plan_defaults()
    {
        using var owner = await api.PlatformOwnerAsync();
        var slug = ApiFixture.UniqueSlug("city");

        var response = await owner.PostJsonAsync("/api/v1/platform/hospitals", new
        {
            name = "  City Hospital ",
            slug = slug.ToUpperInvariant(),
            plan = "Standard",
            contactPhone = "021 34567890",
            city = "Karachi",
        });
        var body = await response.JsonAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/v1/platform/hospitals/{body.GetProperty("id").GetString()}", response.Headers.Location?.OriginalString);
        Assert.Equal("City Hospital", body.GetProperty("name").GetString());
        Assert.Equal(slug, body.GetProperty("slug").GetString());
        Assert.Equal("Active", body.GetProperty("status").GetString());
        Assert.Equal("Standard", body.GetProperty("plan").GetString());
        Assert.Equal(50, body.GetProperty("limits").GetProperty("maxDoctors").GetInt32());
        Assert.Equal("Asia/Karachi", body.GetProperty("timeZoneId").GetString());
        Assert.Equal("+922134567890", body.GetProperty("contactPhone").GetString());
    }

    [Fact]
    public async Task Duplicate_address_name_is_a_conflict()
    {
        using var owner = await api.PlatformOwnerAsync();
        var slug = ApiFixture.UniqueSlug("dup");
        await CreateAsync(owner, slug);

        var again = await owner.PostJsonAsync("/api/v1/platform/hospitals", new { name = "Another", slug });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("slug_taken", await again.ProblemCodeAsync());
    }

    [Theory]
    [InlineData("ab", "slug")]
    [InlineData("api", "slug")]
    [InlineData("bad slug", "slug")]
    public async Task Invalid_input_returns_field_errors(string slug, string field)
    {
        using var owner = await api.PlatformOwnerAsync();
        var response = await owner.PostJsonAsync("/api/v1/platform/hospitals", new { name = "Valid Name", slug });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", await response.ProblemCodeAsync());
        Assert.True((await response.JsonAsync()).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Unknown_plan_value_is_a_bad_request() 
    {
        using var owner = await api.PlatformOwnerAsync();
        var response = await owner.PostJsonAsync("/api/v1/platform/hospitals",
            new { name = "Valid Name", slug = ApiFixture.UniqueSlug("plan"), plan = "Gold" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_searches_filters_and_pages()
    {
        using var owner = await api.PlatformOwnerAsync();
        var marker = Guid.NewGuid().ToString("N")[..6];
        for (var i = 0; i < 3; i++)
        {
            await CreateAsync(owner, ApiFixture.UniqueSlug("list"), $"Search {marker} {i}");
        }

        var page1 = await (await owner.GetAsync(new Uri($"/api/v1/platform/hospitals?search={marker}&pageSize=2", UriKind.Relative))).JsonAsync();
        var page2 = await (await owner.GetAsync(new Uri($"/api/v1/platform/hospitals?search={marker.ToUpperInvariant()}&pageSize=2&page=2", UriKind.Relative))).JsonAsync();

        Assert.Equal(3, page1.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, page1.GetProperty("items").GetArrayLength());
        Assert.Equal(2, page1.GetProperty("totalPages").GetInt32());
        Assert.Equal(1, page2.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Owner_edits_details_and_plan_limits()
    {
        using var owner = await api.PlatformOwnerAsync();
        var id = (await CreateAsync(owner, ApiFixture.UniqueSlug("edit"))).GetProperty("id").GetString();

        var updated = await owner.PutJsonAsync($"/api/v1/platform/hospitals/{id}", new
        {
            name = "City Hospital Clifton",
            timeZoneId = "Asia/Dubai",
            contactPhone = (string?)null,
            contactEmail = "desk@city.example",
            address = "Block 5",
            city = "Karachi",
        });
        var plan = await owner.PutJsonAsync($"/api/v1/platform/hospitals/{id}/plan", new
        {
            plan = "Premium",
            limits = new { maxDoctors = 30, maxStaff = 60, maxMonthlyAppointments = (int?)null },
        });
        var badLimits = await owner.PutJsonAsync($"/api/v1/platform/hospitals/{id}/plan", new
        {
            plan = "Basic",
            limits = new { maxDoctors = 0, maxStaff = 5, maxMonthlyAppointments = 10 },
        });

        Assert.Equal("City Hospital Clifton", (await updated.JsonAsync()).GetProperty("name").GetString());
        var limits = (await plan.JsonAsync()).GetProperty("limits");
        Assert.Equal(30, limits.GetProperty("maxDoctors").GetInt32());
        Assert.Equal(JsonValueKind.Null, limits.GetProperty("maxMonthlyAppointments").ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, badLimits.StatusCode);
    }

    [Fact]
    public async Task Pausing_closes_the_hospital_and_resuming_reopens_it()
    {
        using var owner = await api.PlatformOwnerAsync();
        using var visitor = api.NewClient();
        var slug = ApiFixture.UniqueSlug("pause");
        var id = (await CreateAsync(owner, slug)).GetProperty("id").GetString();

        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync(new Uri($"/api/v1/h/{slug}", UriKind.Relative))).StatusCode);

        await owner.PostJsonAsync($"/api/v1/platform/hospitals/{id}/pause");
        var paused = await visitor.GetAsync(new Uri($"/api/v1/h/{slug}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, paused.StatusCode);
        Assert.Equal("hospital_paused", await paused.ProblemCodeAsync());

        var pauseAgain = await owner.PostJsonAsync($"/api/v1/platform/hospitals/{id}/pause");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, pauseAgain.StatusCode);

        await owner.PostJsonAsync($"/api/v1/platform/hospitals/{id}/resume");
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync(new Uri($"/api/v1/h/{slug}", UriKind.Relative))).StatusCode);
    }

    [Fact]
    public async Task Removed_hospital_disappears_and_keeps_its_address_name()
    {
        using var owner = await api.PlatformOwnerAsync();
        using var visitor = api.NewClient();
        var slug = ApiFixture.UniqueSlug("gone");
        var id = (await CreateAsync(owner, slug)).GetProperty("id").GetString();

        var removed = await owner.PostJsonAsync($"/api/v1/platform/hospitals/{id}/remove");
        var publicPage = await visitor.GetAsync(new Uri($"/api/v1/h/{slug}", UriKind.Relative));
        var defaultList = await (await owner.GetAsync(new Uri($"/api/v1/platform/hospitals?search={slug}", UriKind.Relative))).JsonAsync();
        var removedList = await (await owner.GetAsync(new Uri($"/api/v1/platform/hospitals?search={slug}&status=Removed", UriKind.Relative))).JsonAsync();
        var reuse = await owner.PostJsonAsync("/api/v1/platform/hospitals", new { name = "New One", slug });
        var resume = await owner.PostJsonAsync($"/api/v1/platform/hospitals/{id}/resume");

        Assert.Equal("Removed", (await removed.JsonAsync()).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NotFound, publicPage.StatusCode);
        Assert.Equal("hospital_not_found", await publicPage.ProblemCodeAsync());
        Assert.Equal(0, defaultList.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, removedList.GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, reuse.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resume.StatusCode);
    }

    [Fact]
    public async Task Unknown_hospital_is_not_found()
    {
        using var owner = await api.PlatformOwnerAsync();
        var response = await owner.GetAsync(new Uri($"/api/v1/platform/hospitals/{Guid.NewGuid()}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.NewClient().GetAsync(new Uri("/api/v1/h/no-such-hospital", UriKind.Relative))).StatusCode);
    }
}
