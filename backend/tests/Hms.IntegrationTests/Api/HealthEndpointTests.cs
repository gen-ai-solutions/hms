using System.Net;
using System.Net.Http.Json;
using Hms.IntegrationTests.Infrastructure;

namespace Hms.IntegrationTests.Api;

[Collection(PostgresTestGroup.Name)]
public sealed class HealthEndpointTests(PostgresFixture postgres)
{
    private sealed record HealthBody(string Status, List<CheckBody> Checks);

    private sealed record CheckBody(string Name, string Status);

    [Fact]
    public async Task Live_is_healthy_and_runs_no_dependency_checks()
    {
        await using var factory = new HmsApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<HealthBody>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body!.Status);
        Assert.Empty(body.Checks);
    }

    [Fact]
    public async Task Ready_is_healthy_when_the_database_is_reachable()
    {
        await using var factory = new HmsApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<HealthBody>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var database = Assert.Single(body!.Checks);
        Assert.Equal("database", database.Name);
        Assert.Equal("Healthy", database.Status);
    }

    [Fact]
    public async Task Ready_returns_503_when_the_database_is_unreachable()
    {
        // Nothing listens on port 1; migrations are off so startup itself succeeds.
        await using var factory = new HmsApiFactory(
            "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2",
            applyMigrations: false);
        using var client = factory.CreateClient();

        var ready = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), TestContext.Current.CancellationToken);
        var live = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        // The process is still alive, so the platform should not restart it.
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
    }
}
