using Hms.Application.Abstractions;
using Hms.Application.Identity;
using Hms.Application.Setup;
using Hms.Domain.Common;
using Hms.Domain.Doctors;
using Hms.Domain.Hospitals;
using Hms.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Doctors;

/// <summary>Doctor profiles and weekly schedules, as management and department managers run them.</summary>
public interface IDoctorAdminService
{
    Task<IReadOnlyList<DoctorAdminDto>> ListAsync(Guid? departmentId, string? search, CancellationToken ct = default);

    Task<DoctorAdminDto> GetAsync(Guid id, CancellationToken ct = default);

    Task<CreatedDoctorDto> CreateAsync(CreateDoctorRequest request, CancellationToken ct = default);

    Task<DoctorAdminDto> UpdateAsync(Guid id, UpdateDoctorRequest request, CancellationToken ct = default);

    Task<DoctorAdminDto> SetScheduleAsync(Guid id, SetScheduleRequest request, CancellationToken ct = default);

    /// <summary>Reads a profile without the department check (for the doctor themselves).</summary>
    Task<DoctorAdminDto> GetUncheckedAsync(Guid id, CancellationToken ct = default);

    /// <summary>Doctor accounts that have no profile yet (for the "existing account" choice).</summary>
    Task<IReadOnlyList<PersonRef>> ListUnassignedAccountsAsync(CancellationToken ct = default);
}

internal sealed class DoctorAdminService(
    IHmsDbContext db,
    ITenantContext tenant,
    UserManager<ApplicationUser> users,
    ITemporaryPasswordGenerator passwords,
    DepartmentAccess access,
    TimeProvider clock) : IDoctorAdminService
{
    public async Task<IReadOnlyList<DoctorAdminDto>> ListAsync(Guid? departmentId, string? search, CancellationToken ct = default)
    {
        var managed = await access.ManagedDepartmentsAsync(ct);
        var q = Query();
        if (managed is not null) q = q.Where(x => managed.Contains(x.Doctor.DepartmentId));
        if (departmentId is { } dep) q = q.Where(x => x.Doctor.DepartmentId == dep);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            q = q.Where(x => x.User.FullName.ToLower().Contains(term) || x.Doctor.Specialty.ToLower().Contains(term));
        }

        return [.. (await q.OrderBy(x => x.User.FullName).ToListAsync(ct)).Select(Map)];
    }

    public async Task<DoctorAdminDto> GetUncheckedAsync(Guid id, CancellationToken ct = default) =>
        Map(await Query().FirstOrDefaultAsync(x => x.Doctor.Id == id, ct) ?? throw new NotFoundException("Doctor"));

    public async Task<DoctorAdminDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var row = await Query().FirstOrDefaultAsync(x => x.Doctor.Id == id, ct) ?? throw new NotFoundException("Doctor");
        await access.EnsureCanManageAsync(row.Doctor.DepartmentId, ct);
        return Map(row);
    }

    public async Task<CreatedDoctorDto> CreateAsync(CreateDoctorRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if ((request.UserId is null) == (request.NewAccount is null))
        {
            throw new ValidationException("userId", "Choose an existing doctor account or enter the details for a new one.");
        }

        await EnsureDepartmentAsync(request.DepartmentId, ct);
        await EnsureWithinDoctorLimitAsync(ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        ApplicationUser user;
        string? temporary = null;
        if (request.UserId is { } userId)
        {
            user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Role == UserRole.Doctor, ct)
                ?? throw new ValidationException("userId", "Choose a doctor account of this hospital.");
            if (await db.Doctors.AnyAsync(d => d.UserId == userId, ct))
            {
                throw new ConflictException("doctor_profile_exists", "This account already has a doctor profile.");
            }
        }
        else
        {
            var account = request.NewAccount!;
            await EnsureWithinStaffLimitAsync(ct);
            user = ApplicationUser.Create(tenant.RequiredHospitalId, UserRole.Doctor, PhoneNumber.ParseMobile(account.Phone),
                account.FullName, clock.GetUtcNow());
            user.Email = string.IsNullOrWhiteSpace(account.Email) ? null : account.Email.Trim();
            user.MustChangePassword = true;
            temporary = passwords.Generate();
            IdentityErrors.ThrowIfFailed(await users.CreateAsync(user, temporary));
        }

        var doctor = new Doctor(user.Id, request.DepartmentId);
        doctor.UpdateProfile(request.DepartmentId, request.Specialty, request.Qualifications, request.RegistrationNumber,
            request.ConsultationFee, request.SlotMinutes ?? Doctor.DefaultSlotMinutes, acceptingBookings: true, request.Bio);
        await EnsureUniqueRegistrationAsync(doctor.RegistrationNumber, null, ct);
        db.Doctors.Add(doctor);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new CreatedDoctorDto(await GetAsync(doctor.Id, ct), temporary);
    }

    public async Task<DoctorAdminDto> UpdateAsync(Guid id, UpdateDoctorRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var doctor = await FindAsync(id, ct);
        if (doctor.DepartmentId != request.DepartmentId)
        {
            await EnsureDepartmentAsync(request.DepartmentId, ct);
            // The sessions must fit the new department's hours too.
            doctor.SetSchedule(doctor.Schedule, await HoursForAsync(request.DepartmentId, ct));
        }

        doctor.UpdateProfile(request.DepartmentId, request.Specialty, request.Qualifications, request.RegistrationNumber,
            request.ConsultationFee, request.SlotMinutes, request.IsAcceptingBookings, request.Bio);
        await EnsureUniqueRegistrationAsync(doctor.RegistrationNumber, id, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<DoctorAdminDto> SetScheduleAsync(Guid id, SetScheduleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var doctor = await db.Doctors.FirstOrDefaultAsync(d => d.Id == id, ct) ?? throw new NotFoundException("Doctor");
        await access.EnsureCanManageAsync(doctor.DepartmentId, ct);
        doctor.SetSchedule((request.Sessions ?? []).Select(s => s.ToDomain()), await HoursForAsync(doctor.DepartmentId, ct));
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<IReadOnlyList<PersonRef>> ListUnassignedAccountsAsync(CancellationToken ct = default) =>
        await db.Users.Where(u => u.Role == UserRole.Doctor && u.IsActive && !db.Doctors.Any(d => d.UserId == u.Id))
            .OrderBy(u => u.FullName).Select(u => new PersonRef(u.Id, u.FullName)).ToListAsync(ct);

    /// <summary>The department's own hours, else the hospital's, else no limit.</summary>
    internal async Task<IReadOnlyList<Domain.Scheduling.TimeRange>?> HoursForAsync(Guid departmentId, CancellationToken ct)
    {
        var department = await db.Departments.AsNoTracking().SingleAsync(d => d.Id == departmentId, ct);
        return department.OpeningHours ?? (await HospitalSetupService.LoadSettingsAsync(db, tenant, ct)).HoursLimit;
    }

    private async Task<Doctor> FindAsync(Guid id, CancellationToken ct) =>
        await db.Doctors.FirstOrDefaultAsync(d => d.Id == id, ct) ?? throw new NotFoundException("Doctor");

    private async Task EnsureDepartmentAsync(Guid departmentId, CancellationToken ct)
    {
        if (!await db.Departments.AnyAsync(d => d.Id == departmentId && d.IsActive, ct))
        {
            throw new ValidationException("departmentId", "Choose an active department.");
        }
    }

    private async Task EnsureUniqueRegistrationAsync(string registration, Guid? exceptId, CancellationToken ct)
    {
        if (await db.Doctors.AnyAsync(d => d.RegistrationNumber == registration && d.Id != exceptId, ct))
        {
            throw new ConflictException("registration_exists", "Another doctor here has this registration number.");
        }
    }

    private async Task EnsureWithinDoctorLimitAsync(CancellationToken ct)
    {
        var limit = await PlanLimitAsync(h => h.Limits.MaxDoctors, ct);
        if (limit is null) return;
        var active = await (from d in db.Doctors join u in db.Users on d.UserId equals u.Id where u.IsActive select d).CountAsync(ct);
        if (active >= limit)
        {
            throw new BusinessRuleException("doctor_limit_reached",
                $"Your plan allows {limit} doctors. Ask the platform owner to raise the limit.");
        }
    }

    private async Task EnsureWithinStaffLimitAsync(CancellationToken ct)
    {
        var limit = await PlanLimitAsync(h => h.Limits.MaxStaff, ct);
        if (limit is not null && await db.Users.CountAsync(u => u.IsActive && u.Role != UserRole.Patient, ct) >= limit)
        {
            throw new BusinessRuleException("staff_limit_reached",
                $"Your plan allows {limit} active staff accounts. Disable an account or ask the platform owner to raise the limit.");
        }
    }

    private async Task<int?> PlanLimitAsync(System.Linq.Expressions.Expression<Func<Hospital, int?>> limit, CancellationToken ct)
    {
        var id = tenant.RequiredHospitalId;
        return await db.Hospitals.Where(h => h.Id == id).Select(limit).SingleAsync(ct);
    }

    // A class with init properties (not a positional record) so EF can filter on its members.
    private sealed class Row
    {
        public required Doctor Doctor { get; init; }

        public required ApplicationUser User { get; init; }

        public required string DepartmentName { get; init; }
    }

    private IQueryable<Row> Query() =>
        from d in db.Doctors.AsNoTracking()
        join u in db.Users.AsNoTracking() on d.UserId equals u.Id
        join dep in db.Departments.AsNoTracking() on d.DepartmentId equals dep.Id
        select new Row { Doctor = d, User = u, DepartmentName = dep.Name };

    private static DoctorAdminDto Map(Row r) => new(
        r.Doctor.Id, r.User.Id, r.User.FullName, r.User.PhoneNumber ?? string.Empty, r.User.IsActive, r.Doctor.DepartmentId,
        r.DepartmentName, r.Doctor.Specialty, r.Doctor.Qualifications, r.Doctor.RegistrationNumber, r.Doctor.ConsultationFee,
        r.Doctor.SlotMinutes, r.Doctor.IsAcceptingBookings, r.Doctor.Bio, [.. r.Doctor.Schedule.Select(TimeRangeDto.From)]);
}
