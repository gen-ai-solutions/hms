using Hms.Application.Abstractions;
using Hms.Domain.Hospitals;
using Hms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Hms.Infrastructure.Tenancy;

/// <summary>
/// Resolves a hospital by slug with a 30-second cache. The hospitals table has no
/// tenant filter, so this works before any scope is chosen. Changes made through the
/// platform service invalidate the entry immediately; the expiry covers other instances.
/// </summary>
internal sealed class HospitalDirectory(HmsDbContext db, IMemoryCache cache) : IHospitalDirectory
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);

    public async Task<HospitalSnapshot?> FindBySlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        var key = CacheKey(HospitalSlug.Normalize(slug));
        if (cache.TryGetValue(key, out HospitalSnapshot? cached))
        {
            return cached;
        }

        var normalized = HospitalSlug.Normalize(slug);
        var snapshot = await db.Hospitals.AsNoTracking()
            .Where(h => h.Slug == normalized)
            .Select(h => new HospitalSnapshot(h.Id, h.Slug, h.Name, h.Status, h.TimeZoneId))
            .SingleOrDefaultAsync(cancellationToken);

        // Misses are cached too, so probing random addresses cannot hammer the database.
        cache.Set(key, snapshot, CacheFor);
        return snapshot;
    }

    public void Invalidate(string slug) => cache.Remove(CacheKey(HospitalSlug.Normalize(slug)));

    private static string CacheKey(string slug) => $"hospital:{slug}";
}
