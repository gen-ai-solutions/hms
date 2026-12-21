using System.Net;
using Hms.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Hms.IntegrationTests.Security;

[Collection(ApiTestGroup.Name)]
public sealed class RateLimitTests(ApiFixture api)
{
    /// <summary>
    /// The in-memory test server has no network, so each request says which address it
    /// "comes from" in an X-Test-Peer header; this runs before the app, as a socket would.
    /// </summary>
    private sealed class PeerAddressFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (http, inner) =>
            {
                http.Connection.RemoteIpAddress = IPAddress.Parse(http.Request.Headers["X-Test-Peer"].FirstOrDefault() ?? "198.51.100.1");
                await inner();
            });
            next(app);
        };
    }

    private static HttpRequestMessage Login(string peer, string? forwardedFor = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/platform/auth/login")
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { phone = "03001112233", password = "a guess" }),
        };
        request.Headers.Add("X-Test-Peer", peer);
        if (forwardedFor is not null) request.Headers.Add("X-Forwarded-For", forwardedFor);
        return request;
    }

    [Fact]
    public async Task Too_many_logins_from_one_address_are_refused_and_only_a_trusted_proxy_can_name_the_client()
    {
        await using var limited = api.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimiting:Enabled", "true");
            b.UseSetting("RateLimiting:AuthPerMinute", "3");
            b.ConfigureTestServices(s => s.AddSingleton<IStartupFilter, PeerAddressFilter>());
        });
        using var client = limited.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        // A client on the internet, connecting directly.
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Login("203.0.113.10"))).StatusCode);
        }

        var refused = await client.SendAsync(Login("203.0.113.10"));
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("too_many_requests", await refused.ProblemCodeAsync());
        Assert.True(refused.Headers.RetryAfter?.Delta > TimeSpan.Zero);

        // It cannot claim to be someone else: its X-Forwarded-For is ignored.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.SendAsync(Login("203.0.113.10", "192.0.2.99"))).StatusCode);

        // Another client has its own allowance.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Login("203.0.113.11"))).StatusCode);

        // Through the web app (a private address) each real client is counted on its own.
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Login("10.0.0.5", "192.0.2.1"))).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.SendAsync(Login("10.0.0.5", "192.0.2.1"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Login("10.0.0.5", "192.0.2.2"))).StatusCode);

        // The web app without TRUST_PROXY names no client. Everyone would share its address,
        // so no limit applies rather than locking the whole platform out (account lockout still does).
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Login("10.0.0.5"))).StatusCode);
        }

        // The health checks are never limited.
        using var health = new HttpRequestMessage(HttpMethod.Get, "/health/ready");
        health.Headers.Add("X-Test-Peer", "203.0.113.10");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(health)).StatusCode);
    }

    [Fact]
    public async Task Every_answer_carries_the_security_headers()
    {
        using var client = api.NewClient();
        var response = await client.GetAsync("/api/v1/system/info");
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.True(response.Headers.CacheControl?.NoStore);
    }
}
