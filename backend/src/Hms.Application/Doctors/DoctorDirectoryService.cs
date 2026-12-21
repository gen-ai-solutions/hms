using Hms.Application.Abstractions;
using Hms.Application.Setup;
using Hms.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Doctors;

/// <summary>What patients and the public see about doctors, and a doctor's own profile.</summary>
public interface IDoctorDirectoryService
{
    /// <summary>Doctors taking bookings in active departments, with active accounts.</summary>
    Task<IReadOnlyList<PublicDoctorDto>> ListPublicAsync(Guid? departmentId, string? search, CancellationToken ct = default);

    Task<PublicDoctorDto> GetPublicAsync(Guid id, CancellationToken ct = default);

    Task<DoctorAdminDto> GetMineAsync(CancellationToken ct = default);
}

internal sealed class DoctorDirectoryService(IHmsDbContext db, ICurrentUser currentUser, IDoctorAdminService admin) : IDoctorDirectoryService
{
    public async Task<IReadOnlyList<PublicDoctorDto>> ListPublicAsync(Guid? departmentId, string? search, CancellationToken ct = default)
    {
        var q = PublicQuery();
        if (departmentId is { } dep) q = q.Where(x => x.Doctor.DepartmentId == dep);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            q = q.Where(x => x.Name.ToLower().Contains(term) || x.Doctor.Specialty.ToLower().Contains(term) || x.Department.ToLower().Contains(term));
        }

        return [.. (await q.OrderBy(x => x.Name).ToListAsync(ct)).Select(Map)];
    }

    public async Task<PublicDoctorDto> GetPublicAsync(Guid id, CancellationToken ct = default) =>
        Map(await PublicQuery().FirstOrDefaultAsync(x => x.Doctor.Id == id, ct) ?? throw new NotFoundException("Doctor"));

    public async Task<DoctorAdminDto> GetMineAsync(CancellationToken ct = default)
    {
        var userId = currentUser.RequiredUserId;
        var id = await db.Doctors.Where(d => d.UserId == userId).Select(d => (Guid?)d.Id).FirstOrDefaultAsync(ct)
            ?? throw new BusinessRuleException("no_doctor_profile", "Your doctor profile has not been set up yet. Ask management.");
        // A doctor may read their own profile even though they do not manage the department.
        return await admin.GetUncheckedAsync(id, ct);
    }

    private sealed class Row
    {
        public required Domain.Doctors.Doctor Doctor { get; init; }

        public required string Name { get; init; }

        public required string Department { get; init; }
    }

    private IQueryable<Row> PublicQuery() =>
        from d in db.Doctors.AsNoTracking()
        join u in db.Users.AsNoTracking() on d.UserId equals u.Id
        join dep in db.Departments.AsNoTracking() on d.DepartmentId equals dep.Id
        where d.IsAcceptingBookings && u.IsActive && dep.IsActive
        select new Row { Doctor = d, Name = u.FullName, Department = dep.Name };

    private static PublicDoctorDto Map(Row r) => new(
        r.Doctor.Id, r.Name, r.Doctor.DepartmentId, r.Department, r.Doctor.Specialty, r.Doctor.Qualifications,
        r.Doctor.ConsultationFee, r.Doctor.SlotMinutes, r.Doctor.Bio, [.. r.Doctor.Schedule.Select(TimeRangeDto.From)]);
}
