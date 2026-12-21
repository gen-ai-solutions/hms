namespace Hms.Application.Abstractions;

/// <summary>
/// Looks hospitals up by their address name, with a short cache, so scoping a request
/// does not cost a database query each time.
/// </summary>
public interface IHospitalDirectory
{
    /// <summary>The hospital with this slug in any status, or null if no such hospital exists.</summary>
    Task<HospitalSnapshot?> FindBySlugAsync(string slug, CancellationToken cancellationToken = default);

    /// <summary>Forgets the cached entry, so a pause or removal takes effect at once.</summary>
    void Invalidate(string slug);
}
