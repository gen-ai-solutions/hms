using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Hms.Api.HealthChecks;

/// <summary>
/// Writes health results as small JSON documents, for example:
/// <c>{"status":"Healthy","totalDurationMs":4.2,"checks":[{"name":"database","status":"Healthy","durationMs":3.9}]}</c>.
/// Exception details are never included: health endpoints are unauthenticated.
/// </summary>
internal static class HealthResponseWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";

        var body = new HealthResponse(
            report.Status.ToString(),
            Math.Round(report.TotalDuration.TotalMilliseconds, 1),
            [.. report.Entries.Select(e => new HealthCheckResponse(
                e.Key,
                e.Value.Status.ToString(),
                Math.Round(e.Value.Duration.TotalMilliseconds, 1)))]);

        return context.Response.WriteAsJsonAsync(body, JsonOptions);
    }
}

/// <summary>Overall health.</summary>
internal sealed record HealthResponse(string Status, double TotalDurationMs, IReadOnlyList<HealthCheckResponse> Checks);

/// <summary>One dependency's health.</summary>
internal sealed record HealthCheckResponse(string Name, string Status, double DurationMs);
