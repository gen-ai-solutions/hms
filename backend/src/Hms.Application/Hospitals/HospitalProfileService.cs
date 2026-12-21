using Hms.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Hospitals;

/// <summary>What anyone may see about a hospital: its public page.</summary>
public sealed record HospitalProfile(
    string Name, string Slug, string TimeZoneId, string? ContactPhone, string? ContactEmail, string? Address, string? City);

public sealed record DepartmentSummary(Guid Id, string Name, string? Description);

public interface IHospitalProfileService
{
    Task<HospitalProfile> GetCurrentAsync(CancellationToken ct = default);

    Task<IReadOnlyList<DepartmentSummary>> ListActiveDepartmentsAsync(CancellationToken ct = default);
}

/// <summary>Reads the current hospital (already resolved by the tenant middleware).</summary>
internal sealed class HospitalProfileService(IHmsDbContext db, ITenantContext tenant) : IHospitalProfileService
{
    public async Task<HospitalProfile> GetCurrentAsync(CancellationToken ct = default)
    {
        var id = tenant.RequiredHospitalId;
        return await db.Hospitals.AsNoTracking()
            .Where(h => h.Id == id)
            .Select(h => new HospitalProfile(h.Name, h.Slug, h.TimeZoneId, h.ContactPhone, h.ContactEmail, h.Address, h.City))
            .SingleAsync(ct);
    }

    public async Task<IReadOnlyList<DepartmentSummary>> ListActiveDepartmentsAsync(CancellationToken ct = default) =>
        // No hospital filter written here on purpose: the global query filter adds it.
        await db.Departments.AsNoTracking()
            .Where(d => d.IsActive)
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentSummary(d.Id, d.Name, d.Description))
            .ToListAsync(ct);
}
