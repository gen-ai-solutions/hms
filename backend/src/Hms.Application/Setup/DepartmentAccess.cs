using Hms.Application.Abstractions;
using Hms.Domain.Common;
using Hms.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Setup;

/// <summary>
/// Which departments the signed-in user may run. Management runs all of them; a manager
/// only the departments management assigned to them. Everyone else, none.
/// </summary>
public sealed class DepartmentAccess(IHmsDbContext db, ICurrentUser currentUser)
{
    /// <summary>Null means "every department".</summary>
    public async Task<IReadOnlySet<Guid>?> ManagedDepartmentsAsync(CancellationToken ct)
    {
        if (currentUser.Role == UserRole.Management) return null;
        if (currentUser.Role != UserRole.Manager) return new HashSet<Guid>();
        var userId = currentUser.RequiredUserId;
        return (await db.DepartmentManagers.Where(m => m.UserId == userId).Select(m => m.DepartmentId).ToListAsync(ct)).ToHashSet();
    }

    public async Task EnsureCanManageAsync(Guid departmentId, CancellationToken ct)
    {
        var managed = await ManagedDepartmentsAsync(ct);
        if (managed is not null && !managed.Contains(departmentId))
        {
            throw new ForbiddenException("not_your_department", "You can only manage the departments assigned to you.");
        }
    }
}
