using Hms.Application.Abstractions;
using Hms.Domain.Common;
using Hms.Domain.Hospitals;
using Hms.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Setup;

/// <summary>Management's hospital setup: settings, holidays and departments.</summary>
public interface IHospitalSetupService
{
    Task<HospitalSettingsDto> GetSettingsAsync(CancellationToken ct = default);

    Task<HospitalSettingsDto> UpdateSettingsAsync(HospitalSettingsDto request, CancellationToken ct = default);

    Task<IReadOnlyList<HolidayDto>> ListHolidaysAsync(int? year, CancellationToken ct = default);

    Task<HolidayDto> AddHolidayAsync(CreateHolidayRequest request, CancellationToken ct = default);

    Task DeleteHolidayAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<DepartmentAdminDto>> ListDepartmentsAsync(CancellationToken ct = default);

    Task<DepartmentAdminDto> GetDepartmentAsync(Guid id, CancellationToken ct = default);

    Task<DepartmentAdminDto> CreateDepartmentAsync(SaveDepartmentRequest request, CancellationToken ct = default);

    Task<DepartmentAdminDto> UpdateDepartmentAsync(Guid id, SaveDepartmentRequest request, CancellationToken ct = default);

    Task<DepartmentAdminDto> SetDepartmentActiveAsync(Guid id, bool active, CancellationToken ct = default);

    Task<DepartmentAdminDto> SetManagersAsync(Guid id, SetManagersRequest request, CancellationToken ct = default);
}

internal sealed class HospitalSetupService(IHmsDbContext db, ITenantContext tenant, TimeProvider clock) : IHospitalSetupService
{
    public const int MaxDepartments = 100;

    public async Task<HospitalSettingsDto> GetSettingsAsync(CancellationToken ct = default) =>
        ToDto(await LoadSettingsAsync(db, tenant, ct));

    /// <summary>The hospital's settings, created with the defaults the first time.</summary>
    internal static async Task<HospitalSettings> LoadSettingsAsync(IHmsDbContext db, ITenantContext tenant, CancellationToken ct)
    {
        var id = tenant.RequiredHospitalId;
        var settings = await db.HospitalSettings.FirstOrDefaultAsync(s => s.HospitalId == id, ct);
        if (settings is null)
        {
            settings = new HospitalSettings(id);
            db.HospitalSettings.Add(settings);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Created by a parallel request a moment ago: use that one.
                db.HospitalSettings.Entry(settings).State = EntityState.Detached;
                settings = await db.HospitalSettings.SingleAsync(s => s.HospitalId == id, ct);
            }
        }

        return settings;
    }

    public async Task<HospitalSettingsDto> UpdateSettingsAsync(HospitalSettingsDto request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var settings = await LoadSettingsAsync(db, tenant, ct);
        settings.Update(request.OpeningHours?.Select(r => r.ToDomain()), request.CancellationCutoffMinutes,
            request.BookingWindowDays, request.MinimumNoticeMinutes, request.SendReminders);

        // Departments without their own hours follow the hospital's: their doctors must still fit.
        var followers = await db.Departments.Where(d => d.IsActive).ToListAsync(ct);
        var followerIds = followers.Where(d => d.OpeningHours is null).Select(d => d.Id).ToList();
        var doctors = await db.Doctors.Where(d => followerIds.Contains(d.DepartmentId)).ToListAsync(ct);
        if (doctors.Any(d => d.Schedule.Any(x => !Domain.Scheduling.WeeklyHours.Allows(settings.HoursLimit, x.Day, x.Start, x.End))))
        {
            throw new BusinessRuleException("schedules_outside_hours",
                "Some doctors' weekly sessions fall outside these hours. Change their schedules first.");
        }

        await db.SaveChangesAsync(ct);
        return ToDto(settings);
    }

    public async Task<IReadOnlyList<HolidayDto>> ListHolidaysAsync(int? year, CancellationToken ct = default)
    {
        var q = db.Holidays.AsNoTracking();
        if (year is { } y) q = q.Where(h => h.Date >= new DateOnly(y, 1, 1) && h.Date <= new DateOnly(y, 12, 31));
        return await q.OrderBy(h => h.Date).Select(h => new HolidayDto(h.Id, h.Date, h.Name)).ToListAsync(ct);
    }

    public async Task<HolidayDto> AddHolidayAsync(CreateHolidayRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (request.Date < today.AddDays(-1))
        {
            throw new ValidationException("date", "Choose today or a later date.");
        }

        if (await db.Holidays.AnyAsync(h => h.Date == request.Date, ct))
        {
            throw new ConflictException("holiday_exists", "This date is already a holiday.");
        }

        var holiday = new Holiday(request.Date, request.Name);
        db.Holidays.Add(holiday);
        await db.SaveChangesAsync(ct);
        return new HolidayDto(holiday.Id, holiday.Date, holiday.Name);
    }

    public async Task DeleteHolidayAsync(Guid id, CancellationToken ct = default)
    {
        var holiday = await db.Holidays.FirstOrDefaultAsync(h => h.Id == id, ct) ?? throw new NotFoundException("Holiday");
        db.Holidays.Remove(holiday);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<DepartmentAdminDto>> ListDepartmentsAsync(CancellationToken ct = default)
    {
        var departments = await db.Departments.AsNoTracking().OrderByDescending(d => d.IsActive).ThenBy(d => d.Name).ToListAsync(ct);
        return await ToDtosAsync(departments, ct);
    }

    public async Task<DepartmentAdminDto> GetDepartmentAsync(Guid id, CancellationToken ct = default) =>
        (await ToDtosAsync([await FindAsync(id, ct)], ct))[0];

    public async Task<DepartmentAdminDto> CreateDepartmentAsync(SaveDepartmentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await db.Departments.CountAsync(ct) >= MaxDepartments)
        {
            throw new BusinessRuleException("department_limit_reached", $"A hospital can have at most {MaxDepartments} departments.");
        }

        var department = new Department(request.Name, request.Description);
        department.SetOpeningHours(request.OpeningHours?.Select(r => r.ToDomain()));
        await EnsureUniqueNameAsync(department.Name, null, ct);
        db.Departments.Add(department);
        await db.SaveChangesAsync(ct);
        return await GetDepartmentAsync(department.Id, ct);
    }

    public async Task<DepartmentAdminDto> UpdateDepartmentAsync(Guid id, SaveDepartmentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var department = await FindAsync(id, ct);
        department.Rename(request.Name, request.Description);
        department.SetOpeningHours(request.OpeningHours?.Select(r => r.ToDomain()));
        await EnsureUniqueNameAsync(department.Name, id, ct);

        // New hours must still contain every doctor's sessions, or slots would be offered while closed.
        var hours = department.OpeningHours ?? (await LoadSettingsAsync(db, tenant, ct)).HoursLimit;
        var doctors = await db.Doctors.Where(d => d.DepartmentId == id).ToListAsync(ct);
        foreach (var doctor in doctors)
        {
            if (doctor.Schedule.Any(s => !Domain.Scheduling.WeeklyHours.Allows(hours, s.Day, s.Start, s.End)))
            {
                throw new BusinessRuleException("schedules_outside_hours",
                    "Some doctors' weekly sessions fall outside these hours. Change their schedules first.");
            }
        }

        await db.SaveChangesAsync(ct);
        return await GetDepartmentAsync(id, ct);
    }

    public async Task<DepartmentAdminDto> SetDepartmentActiveAsync(Guid id, bool active, CancellationToken ct = default)
    {
        var department = await FindAsync(id, ct);
        if (!active && department.IsActive)
        {
            if (await db.Doctors.AnyAsync(d => d.DepartmentId == id && d.IsAcceptingBookings, ct))
            {
                throw new BusinessRuleException("department_has_doctors",
                    "Doctors in this department still take bookings. Move them or stop their bookings first.");
            }

            department.Deactivate();
        }
        else if (active)
        {
            department.Activate();
        }

        await db.SaveChangesAsync(ct);
        return await GetDepartmentAsync(id, ct);
    }

    public async Task<DepartmentAdminDto> SetManagersAsync(Guid id, SetManagersRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await FindAsync(id, ct);
        var wanted = (request.UserIds ?? []).Distinct().ToList();
        var valid = await db.Users.Where(u => wanted.Contains(u.Id) && u.Role == UserRole.Manager && u.IsActive)
            .Select(u => u.Id).ToListAsync(ct);
        if (valid.Count != wanted.Count)
        {
            throw new ValidationException("userIds", "Choose active manager accounts only.");
        }

        var current = await db.DepartmentManagers.Where(m => m.DepartmentId == id).ToListAsync(ct);
        db.DepartmentManagers.RemoveRange(current.Where(m => !wanted.Contains(m.UserId)));
        foreach (var userId in wanted.Where(u => current.All(m => m.UserId != u)))
        {
            db.DepartmentManagers.Add(new DepartmentManager(id, userId));
        }

        await db.SaveChangesAsync(ct);
        return await GetDepartmentAsync(id, ct);
    }

    private async Task<Department> FindAsync(Guid id, CancellationToken ct) =>
        await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct) ?? throw new NotFoundException("Department");

    private async Task EnsureUniqueNameAsync(string name, Guid? exceptId, CancellationToken ct)
    {
        var lower = name.ToLower();
        if (await db.Departments.AnyAsync(d => d.Name.ToLower() == lower && d.Id != exceptId, ct))
        {
            throw new ConflictException("department_exists", "A department with this name already exists.");
        }
    }

    private async Task<IReadOnlyList<DepartmentAdminDto>> ToDtosAsync(IReadOnlyList<Department> departments, CancellationToken ct)
    {
        var ids = departments.Select(d => d.Id).ToList();
        var managers = await (from m in db.DepartmentManagers
                              join u in db.Users on m.UserId equals u.Id
                              where ids.Contains(m.DepartmentId)
                              orderby u.FullName
                              select new { m.DepartmentId, u.Id, u.FullName }).ToListAsync(ct);
        var doctorCounts = await db.Doctors.Where(d => ids.Contains(d.DepartmentId))
            .GroupBy(d => d.DepartmentId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return [.. departments.Select(d => new DepartmentAdminDto(
            d.Id, d.Name, d.Description, d.IsActive, d.OpeningHours?.Select(TimeRangeDto.From).ToList(),
            [.. managers.Where(m => m.DepartmentId == d.Id).Select(m => new PersonRef(m.Id, m.FullName))],
            doctorCounts.GetValueOrDefault(d.Id)))];
    }

    private static HospitalSettingsDto ToDto(HospitalSettings s) => new(
        [.. s.OpeningHours.Select(TimeRangeDto.From)], s.CancellationCutoffMinutes, s.BookingWindowDays, s.MinimumNoticeMinutes,
        s.SendReminders);
}
