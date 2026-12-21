using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Hms.Api.Security;

/// <summary>
/// The API is reached through the web app (and, in production, a load balancer). Only those
/// may say who the real client is, through X-Forwarded-For. The addresses they connect from are
/// configured; anyone else's X-Forwarded-For is ignored, so a caller cannot pick an address to
/// dodge rate limits or to fake the address in the session list and audit log.
/// </summary>
public static class ForwardedHeaders
{
    public const string Section = "ForwardedHeaders";

    /// <summary>Private networks: where the web app runs in Docker Compose and in most hosting.</summary>
    private static readonly string[] DefaultNetworks = ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7"];

    public static IServiceCollection AddHmsForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(Section);
        var networks = section.GetSection("KnownNetworks").Get<string[]>() ?? DefaultNetworks;
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
            // One hop: the web app passes on the single address its own proxy gave it.
            options.ForwardLimit = section.GetValue("ForwardLimit", 1);
            // Loopback stays trusted (the web app on the same machine in development).
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            options.KnownProxies.Add(IPAddress.Loopback);
            options.KnownProxies.Add(IPAddress.IPv6Loopback);
            foreach (var cidr in networks)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
            }
        });
        return services;
    }
}
