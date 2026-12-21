using System.Diagnostics;
using Hms.Application.Abstractions;

namespace Hms.Api.Requests;

/// <summary>Where the current request came from, for the audit log.</summary>
internal sealed class RequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? TraceId => Activity.Current?.TraceId.ToString() ?? accessor.HttpContext?.TraceIdentifier;
}
