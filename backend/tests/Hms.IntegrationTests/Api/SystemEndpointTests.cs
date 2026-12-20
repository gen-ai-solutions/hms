using System.Net;
using System.Net.Http.Json;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Api;

[Collection(PostgresTestGroup.Name)]
public sealed class SystemEndpointTests(PostgresFixture postgres)
{
    private sealed record SystemInfoBody(string Name, string Version, DateTimeOffset ServerTimeUtc);

    [Fact]
    public async Task Info_returns_name_version_and_current_utc_time()
    {
        await using var factory = new HmsApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var info = await client.GetFromJsonAsync<SystemInfoBody>(
            new Uri("/api/v1/system/info", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal("HMS", info!.Name);
        Assert.False(string.IsNullOrWhiteSpace(info.Version));
        Assert.Equal(TimeSpan.Zero, info.ServerTimeUtc.Offset);
        Assert.InRange(info.ServerTimeUtc, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details_404()
    {
        await using var factory = new HmsApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/api/v1/does-not-exist", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task OpenApi_document_is_not_published_outside_development()
    {
        await using var factory = new HmsApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
