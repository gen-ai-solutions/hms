using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Errors;

/// <summary>
/// Builds problem-details responses with our extra <c>code</c> field, so the screens can
/// react to a specific failure ("slot_taken") without parsing the message.
/// </summary>
internal static class Problems
{
    public const string TypeBase = "https://hms.local/problems/";

    public static ProblemDetails Create(int status, string code, string title, string? detail = null) => new()
    {
        Status = status,
        Type = TypeBase + code,
        Title = title,
        Detail = detail,
        Extensions = { ["code"] = code },
    };

    /// <summary>Writes a problem response straight from middleware or an event handler.</summary>
    public static async Task WriteAsync(HttpContext context, int status, string code, string title, string? detail = null)
    {
        context.Response.StatusCode = status;
        var service = context.RequestServices.GetRequiredService<IProblemDetailsService>();
        await service.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = Create(status, code, title, detail),
        });
    }
}
