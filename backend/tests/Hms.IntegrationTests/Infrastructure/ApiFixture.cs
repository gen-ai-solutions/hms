using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hms.Application.Abstractions;
using Hms.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Hms.IntegrationTests.Infrastructure;

/// <summary>
/// One PostgreSQL container and one running API, shared by every test in the
/// <see cref="ApiTestGroup"/>. Tests create their own hospitals with unique address
/// names, so they never see each other's data (which is itself what isolation means).
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public PostgresDatabase Database { get; } = new();

    public HmsApiFactory Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await Database.StartAsync();
        Factory = new HmsApiFactory(Database.AppConnectionString, Database.OwnerConnectionString);
        _ = Factory.CreateClient(); // starts the host: migrations and seeding run now
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }

    /// <summary>A new client with its own cookie jar (one browser).</summary>
    public HttpClient NewClient() => Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

    public async Task<HttpClient> PlatformOwnerAsync()
    {
        var client = NewClient();
        var response = await client.PostAsJsonAsync("/api/v1/platform/auth/login",
            new { phone = HmsApiFactory.PlatformOwnerPhone, password = HmsApiFactory.PlatformOwnerPassword }, Json);
        response.EnsureSuccessStatusCode();
        return client;
    }

    public static string UniqueSlug(string prefix = "test") => $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(40, prefix.Length + 13)];

    /// <summary>Runs code against the database in a chosen scope, as a background job would.</summary>
    public async Task InScopeAsync(Action<ITenantContext> scope, Func<HmsDbContext, IServiceProvider, Task> work)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(work);
        await using var serviceScope = Factory.Services.CreateAsyncScope();
        scope(serviceScope.ServiceProvider.GetRequiredService<ITenantContext>());
        await work(serviceScope.ServiceProvider.GetRequiredService<HmsDbContext>(), serviceScope.ServiceProvider);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ApiFixture>
{
    public const string Name = "API";
}
