using Hms.Application.Abstractions;
using Hms.Application.Hospitals;
using Hms.Application.Setup;
using Hms.Domain.Common;
using Hms.Domain.Doctors;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Doctors;

/// <summary>Doctors' time off: requests, decisions and cancellations.</summary>
public interface ITimeOffService
{
    /// <summary>Time off the signed-in manager or management may see and decide.</summary>
    Task<IReadOnlyList<TimeOffDto>> ListForManagersAsync(TimeOffStatus? status, Guid? doctorId, CancellationToken ct = default);

    /// <summary>Entered by a manager: approved at once.</summary>
    Task<TimeOffDto> AddForDoctorAsync(Guid doctorId, TimeOffRequest request, CancellationToken ct = default);

    Task<TimeOffDto> ApproveAsync(Guid id, DecisionRequest request, CancellationToken ct = default);

    Task<TimeOffDto> DeclineAsync(Guid id, DecisionRequest request, CancellationToken ct = default);

    Task<TimeOffDto> CancelAsManagerAsync(Guid id, CancellationToken ct = default);

    /// <summary>The signed-in doctor's own time off, newest first.</summary>
    Task<IReadOnlyList<TimeOffDto>> ListMineAsync(CancellationToken ct = default);

    Task<TimeOffDto> RequestAsync(TimeOffRequest request, CancellationToken ct = default);

    Task<TimeOffDto> CancelMineAsync(Guid id, CancellationToken ct = default);
}

internal sealed class TimeOffService(
    IHmsDbContext db,
    ITenantContext tenant,
    ICurrentUser currentUser,
    DepartmentAccess access,
    TimeProvider clock) : ITimeOffService
{
    public async Task<IReadOnlyList<TimeOffDto>> ListForManagersAsync(TimeOffStatus? status, Guid? doctorId, CancellationToken ct = default)
    {
        var managed = await access.ManagedDepartmentsAsync(ct);
        var q = from t in db.TimeOffs
                join d in db.Doctors on t.DoctorId equals d.Id
                select new { t, d.DepartmentId };
        if (managed is not null) q = q.Where(x => managed.Contains(x.DepartmentId));
        if (status is { } s) q = q.Where(x => x.t.Status == s);
        if (doctorId is { } id) q = q.Where(x => x.t.DoctorId == id);
        // Hide old history by default: anything that ended more than 90 days ago.
        var since = clock.GetUtcNow().AddDays(-90);
        q = q.Where(x => x.t.EndsAt > since);
        var rows = await q.OrderBy(x => x.t.StartsAt).Select(x => x.t).ToListAsync(ct);
        return await MapAsync(rows, ct);
    }

    public async Task<TimeOffDto> AddForDoctorAsync(Guid doctorId, TimeOffRequest request, CancellationToken ct = default)
    {
        var doctor = await db.Doctors.FirstOrDefaultAsync(d => d.Id == doctorId, ct) ?? throw new NotFoundException("Doctor");
        await access.EnsureCanManageAsync(doctor.DepartmentId, ct);
        var timeOff = await NewAsync(doctor.Id, request, ct);
        timeOff.Approve(currentUser.RequiredUserId, null, clock.GetUtcNow());
        db.TimeOffs.Add(timeOff);
        await db.SaveChangesAsync(ct);
        return (await MapAsync([timeOff], ct))[0];
    }

    public Task<TimeOffDto> ApproveAsync(Guid id, DecisionRequest request, CancellationToken ct = default) =>
        DecideAsync(id, t => t.Approve(currentUser.RequiredUserId, request?.Note, clock.GetUtcNow()), ct);

    public Task<TimeOffDto> DeclineAsync(Guid id, DecisionRequest request, CancellationToken ct = default) =>
        DecideAsync(id, t => t.Decline(currentUser.RequiredUserId, request?.Note, clock.GetUtcNow()), ct);

    public Task<TimeOffDto> CancelAsManagerAsync(Guid id, CancellationToken ct = default) =>
        DecideAsync(id, t => t.Cancel(currentUser.RequiredUserId, clock.GetUtcNow()), ct);

    public async Task<IReadOnlyList<TimeOffDto>> ListMineAsync(CancellationToken ct = default)
    {
        var doctor = await MyDoctorAsync(ct);
        var rows = await db.TimeOffs.Where(t => t.DoctorId == doctor.Id).OrderByDescending(t => t.StartsAt).Take(100).ToListAsync(ct);
        return await MapAsync(rows, ct);
    }

    public async Task<TimeOffDto> RequestAsync(TimeOffRequest request, CancellationToken ct = default)
    {
        var doctor = await MyDoctorAsync(ct);
        var timeOff = await NewAsync(doctor.Id, request, ct);
        db.TimeOffs.Add(timeOff);
        await db.SaveChangesAsync(ct);
        return (await MapAsync([timeOff], ct))[0];
    }

    public async Task<TimeOffDto> CancelMineAsync(Guid id, CancellationToken ct = default)
    {
        var doctor = await MyDoctorAsync(ct);
        var timeOff = await db.TimeOffs.FirstOrDefaultAsync(t => t.Id == id && t.DoctorId == doctor.Id, ct)
            ?? throw new NotFoundException("Time off");
        timeOff.Cancel(currentUser.RequiredUserId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return (await MapAsync([timeOff], ct))[0];
    }

    private async Task<TimeOffDto> DecideAsync(Guid id, Action<TimeOff> decide, CancellationToken ct)
    {
        var timeOff = await db.TimeOffs.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Time off");
        var departmentId = await db.Doctors.Where(d => d.Id == timeOff.DoctorId).Select(d => d.DepartmentId).SingleAsync(ct);
        await access.EnsureCanManageAsync(departmentId, ct);
        decide(timeOff);
        await db.SaveChangesAsync(ct);
        return (await MapAsync([timeOff], ct))[0];
    }

    private async Task<Doctor> MyDoctorAsync(CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId;
        return await db.Doctors.FirstOrDefaultAsync(d => d.UserId == userId, ct)
            ?? throw new BusinessRuleException("no_doctor_profile", "Your doctor profile has not been set up yet. Ask management.");
    }

    /// <summary>Turns the local dates and times into instants in the hospital's zone and checks for clashes.</summary>
    private async Task<TimeOff> NewAsync(Guid doctorId, TimeOffRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.EndDate < request.StartDate)
        {
            throw new ValidationException("endDate", "The last day must be on or after the first day.");
        }

        if ((request.StartTime is null) != (request.EndTime is null))
        {
            throw new ValidationException("endTime", "Give both a start and an end time, or neither for whole days.");
        }

        var zone = tenant.Hospital!.TimeZoneId;
        var allDay = request.StartTime is null;
        var start = HospitalClock.ToUtc(request.StartDate, request.StartTime ?? TimeOnly.MinValue, zone, "startTime");
        var end = allDay
            ? HospitalClock.ToUtc(request.EndDate.AddDays(1), TimeOnly.MinValue, zone, "endDate")
            : HospitalClock.ToUtc(request.EndDate, request.EndTime!.Value, zone, "endTime");

        var clash = await db.TimeOffs.AnyAsync(t => t.DoctorId == doctorId
            && (t.Status == TimeOffStatus.Requested || t.Status == TimeOffStatus.Approved)
            && t.StartsAt < end && start < t.EndsAt, ct);
        if (clash)
        {
            throw new ConflictException("time_off_overlaps", "This overlaps time off that is already requested or approved.");
        }

        return TimeOff.Request(doctorId, start, end, request.StartDate, request.EndDate, allDay, request.Reason,
            currentUser.RequiredUserId, clock.GetUtcNow());
    }

    private async Task<IReadOnlyList<TimeOffDto>> MapAsync(IReadOnlyList<TimeOff> rows, CancellationToken ct)
    {
        var doctorIds = rows.Select(r => r.DoctorId).Distinct().ToList();
        var deciderIds = rows.Where(r => r.DecidedBy != null).Select(r => r.DecidedBy!.Value).Distinct().ToList();
        var doctorNames = await (from d in db.Doctors
                                 join u in db.Users on d.UserId equals u.Id
                                 where doctorIds.Contains(d.Id)
                                 select new { d.Id, u.FullName }).ToDictionaryAsync(x => x.Id, x => x.FullName, ct);
        var deciders = await db.Users.Where(u => deciderIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        return [.. rows.Select(t => new TimeOffDto(
            t.Id, t.DoctorId, doctorNames.GetValueOrDefault(t.DoctorId) ?? "", t.StartsAt, t.EndsAt, t.StartDate, t.EndDate,
            t.AllDay, t.Reason, t.Status, t.RequestedAt,
            t.DecidedBy is { } by ? deciders.GetValueOrDefault(by) : null, t.DecidedAt, t.DecisionNote))];
    }
}
