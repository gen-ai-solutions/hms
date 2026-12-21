using Hms.Domain.Common;

namespace Hms.Domain.Hospitals;

/// <summary>A manager assigned to run a department (its doctors' schedules and time off).</summary>
public sealed class DepartmentManager : IHospitalOwned
{
    private DepartmentManager() { }

    public DepartmentManager(Guid departmentId, Guid userId)
    {
        DepartmentId = departmentId;
        UserId = userId;
    }

    public Guid HospitalId { get; private set; }

    public Guid DepartmentId { get; private set; }

    public Guid UserId { get; private set; }
}
