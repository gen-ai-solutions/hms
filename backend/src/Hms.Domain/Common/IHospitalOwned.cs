namespace Hms.Domain.Common;

/// <summary>
/// Marks data that belongs to exactly one hospital (tenant).
/// </summary>
/// <remarks>
/// Every type with this marker is protected twice:
/// 1. EF Core adds <c>WHERE hospital_id = &lt;current hospital&gt;</c> to every query.
/// 2. PostgreSQL row-level security refuses rows of any other hospital, even for raw SQL.
/// <see cref="HospitalId"/> is stamped automatically when the row is first saved,
/// so code never sets it by hand.
/// </remarks>
public interface IHospitalOwned
{
    Guid HospitalId { get; }
}
