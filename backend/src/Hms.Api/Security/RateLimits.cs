using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Hms.Api.Security;

/// <summary>The <c>RateLimiting</c> settings. Limits are per client address.</summary>
public sealed class RateLimitOptions
{
    public const string Section = "RateLimiting";

    /// <summary>Off only in automated tests, which send many logins from one address.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Logins, two-step codes, sign-ups and password resets per minute.</summary>
    public int AuthPerMinute { get; set; } = 10;

    /// <summary>Requests for a password reset code (each one can send a text that costs money) per 15 minutes.</summary>
    public int ResetCodesPer15Minutes { get; set; } = 5;

    /// <summary>All requests per minute, as a backstop against floods. 0 turns it off.</summary>
    public int RequestsPerMinute { get; set; } = 1200;
}

/// <summary>
/// Rate limits, so one address cannot guess passwords across many accounts, send a flood of
/// reset texts, or flood the API. Account lockout (5 wrong passwords) still protects each
/// account on its own; these limits protect the platform as a whole (ADR-0049).
/// </summary>
public static class RateLimits
{
    public const string Auth = "auth";
    public const string ResetCodes = "reset-codes";

    public static IServiceCollection AddHmsRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(RateLimitOptions.Section).Get<RateLimitOptions>() ?? new RateLimitOptions();
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = async (context, ct) =>
            {
                var retry = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var after) ? after : TimeSpan.FromMinutes(1);
                var seconds = (int)Math.Ceiling(retry.TotalSeconds);
                context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many attempts",
                        Detail = $"Too many attempts from this connection. Please wait {Math.Max(1, (seconds + 59) / 60)} minute(s) and try again.",
                        Extensions = { ["code"] = "too_many_requests" },
                    },
                });
            };

            limiter.AddPolicy(Auth, http => Window(http, options.Enabled ? options.AuthPerMinute : 0, TimeSpan.FromMinutes(1)));
            limiter.AddPolicy(ResetCodes, http => Window(http, options.Enabled ? options.ResetCodesPer15Minutes : 0, TimeSpan.FromMinutes(15)));
            if (options.Enabled && options.RequestsPerMinute > 0)
            {
                limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                    http.Request.Path.StartsWithSegments("/health") || ClientKey(http) is not { } key
                        ? RateLimitPartition.GetNoLimiter("none")
                        : RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = options.RequestsPerMinute,
                            Window = TimeSpan.FromMinutes(1),
                        }));
            }
        });
        return services;
    }

    /// <summary>A fixed window per client address; a limit of 0 means no limit.</summary>
    private static RateLimitPartition<string> Window(HttpContext http, int limit, TimeSpan window) =>
        limit <= 0 || ClientKey(http) is not { } key
            ? RateLimitPartition.GetNoLimiter("off")
            : RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = window,
                QueueLimit = 0,
            });

    /// <summary>
    /// The client's address, after <see cref="ForwardedHeaders"/> has applied a trusted
    /// X-Forwarded-For. Null when the request came from the web app without saying whose it is
    /// (TRUST_PROXY not set): then every patient and doctor would share the web app's address,
    /// and one limit for all of them would lock the whole platform out, so no limit applies.
    /// </summary>
    internal static string? ClientKey(HttpContext http)
    {
        var address = http.Connection.RemoteIpAddress;
        if (address is null) return "unknown";
        var forwarded = http.Request.Headers.ContainsKey("X-Original-For");
        if (forwarded) return address.ToString();
        var proxies = http.RequestServices.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        var fromOurProxy = proxies.KnownProxies.Contains(address) || proxies.KnownIPNetworks.Any(n => n.Contains(address));
        return fromOurProxy ? null : address.ToString();
    }
}
