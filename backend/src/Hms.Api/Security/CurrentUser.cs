using System.Security.Claims;
using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Domain.Identity;

namespace Hms.Api.Security;

/// <summary>Reads the signed-in user from the request's claims.</summary>
internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId => Guid.TryParse(Principal?.FindFirstValue(HmsClaims.UserId), out var id) ? id : null;

    public UserRole? Role => Enum.TryParse<UserRole>(Principal?.FindFirstValue(HmsClaims.Role), out var role) ? role : null;

    public string? FullName => Principal?.FindFirstValue(HmsClaims.FullName);

    public Guid? HospitalId => Guid.TryParse(Principal?.FindFirstValue(HmsClaims.HospitalId), out var id) ? id : null;
}
