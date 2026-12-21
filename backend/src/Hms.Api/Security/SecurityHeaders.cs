namespace Hms.Api.Security;

/// <summary>
/// Headers every API answer carries. The API serves JSON only, so it can be strict: nothing
/// may frame it, sniff its content type or keep it in a shared cache.
/// </summary>
public static class SecurityHeaders
{
    public static IApplicationBuilder UseHmsSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (http, next) =>
        {
            http.Response.OnStarting(() =>
            {
                var headers = http.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers["Referrer-Policy"] = "no-referrer";
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                // Patient data must never sit in a browser or proxy cache.
                if (http.Request.Path.StartsWithSegments("/api") && !headers.ContainsKey("Cache-Control"))
                {
                    headers.CacheControl = "no-store";
                }

                return Task.CompletedTask;
            });
            await next();
        });
}
