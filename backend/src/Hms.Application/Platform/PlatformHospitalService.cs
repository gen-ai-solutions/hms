using Hms.Application.Abstractions;
using Hms.Domain.Common;
using Hms.Domain.Hospitals;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Platform;

/// <summary>The platform owner's management of customer hospitals.</summary>
public interface IPlatformHospitalService
{
    Task<PagedResult<HospitalSummary>> ListAsync(HospitalStatus? status, string? search, int? page, int? pageSize, CancellationToken ct = default);

    Task<HospitalDetails> GetAsync(Guid id, CancellationToken ct = default);

    Task<HospitalDetails> CreateAsync(CreateHospitalRequest request, CancellationToken ct = default);

    Task<HospitalDetails> UpdateAsync(Guid id, UpdateHospitalRequest request, CancellationToken ct = default);

    Task<HospitalDetails> ChangePlanAsync(Guid id, ChangePlanRequest request, CancellationToken ct = default);

    Task<HospitalDetails> PauseAsync(Guid id, CancellationToken ct = default);

    Task<HospitalDetails> ResumeAsync(Guid id, CancellationToken ct = default);

    Task<HospitalDetails> RemoveAsync(Guid id, CancellationToken ct = default);
}

internal sealed class PlatformHospitalService(IHmsDbContext db, IHospitalDirectory directory, TimeProvider clock)
    : IPlatformHospitalService
{
    public async Task<PagedResult<HospitalSummary>> ListAsync(
        HospitalStatus? status, string? search, int? page, int? pageSize, CancellationToken ct = default)
    {
        var (p, size) = Paging.Normalize(page, pageSize);
        var query = db.Hospitals.AsNoTracking();

        // Removed hospitals are hidden unless asked for, so the list shows working customers.
        query = status is null
            ? query.Where(h => h.Status != HospitalStatus.Removed)
            : query.Where(h => h.Status == status);

        if (!string.IsNullOrWhiteSpace(search))
        {
            // Case-insensitive "contains"; EF escapes % and _ in the search text.
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(h => h.Name.ToLower().Contains(term) || h.Slug.Contains(term)
                || (h.City != null && h.City.ToLower().Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(h => h.Name)
            .Skip((p - 1) * size)
            .Take(size)
            .Select(h => new HospitalSummary(h.Id, h.Name, h.Slug, h.Status, h.Plan, h.City, h.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<HospitalSummary>(items, p, size, total);
    }

    public async Task<HospitalDetails> GetAsync(Guid id, CancellationToken ct = default) =>
        (await FindAsync(id, ct)).ToDetails();

    public async Task<HospitalDetails> CreateAsync(CreateHospitalRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.GetUtcNow();
        var hospital = Hospital.Create(request.Name, request.Slug, request.Plan, limits: null, request.TimeZoneId, now);
        hospital.UpdateDetails(request.Name, request.TimeZoneId, request.ContactPhone, request.ContactEmail,
            request.Address, request.City, now);

        // Checked here for a friendly message; the unique index still guards against a race.
        if (await db.Hospitals.AnyAsync(h => h.Slug == hospital.Slug, ct))
        {
            throw new ConflictException("slug_taken", $"The address name '{hospital.Slug}' is already used by another hospital.");
        }

        db.Hospitals.Add(hospital);
        await db.SaveChangesAsync(ct);
        return hospital.ToDetails();
    }

    public async Task<HospitalDetails> UpdateAsync(Guid id, UpdateHospitalRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var hospital = await FindAsync(id, ct);
        hospital.UpdateDetails(request.Name, request.TimeZoneId, request.ContactPhone, request.ContactEmail,
            request.Address, request.City, clock.GetUtcNow());
        return await SaveAsync(hospital, ct);
    }

    public async Task<HospitalDetails> ChangePlanAsync(Guid id, ChangePlanRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var hospital = await FindAsync(id, ct);
        hospital.ChangePlan(request.Plan, request.Limits, clock.GetUtcNow());
        return await SaveAsync(hospital, ct);
    }

    public async Task<HospitalDetails> PauseAsync(Guid id, CancellationToken ct = default)
    {
        var hospital = await FindAsync(id, ct);
        hospital.Pause(clock.GetUtcNow());
        return await SaveAsync(hospital, ct);
    }

    public async Task<HospitalDetails> ResumeAsync(Guid id, CancellationToken ct = default)
    {
        var hospital = await FindAsync(id, ct);
        hospital.Resume(clock.GetUtcNow());
        return await SaveAsync(hospital, ct);
    }

    public async Task<HospitalDetails> RemoveAsync(Guid id, CancellationToken ct = default)
    {
        var hospital = await FindAsync(id, ct);
        hospital.Remove(clock.GetUtcNow());
        return await SaveAsync(hospital, ct);
    }

    private async Task<Hospital> FindAsync(Guid id, CancellationToken ct) =>
        await db.Hospitals.FirstOrDefaultAsync(h => h.Id == id, ct) ?? throw new NotFoundException("Hospital");

    private async Task<HospitalDetails> SaveAsync(Hospital hospital, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        // Status and details are cached for request scoping; drop the stale copy.
        directory.Invalidate(hospital.Slug);
        return hospital.ToDetails();
    }
}
