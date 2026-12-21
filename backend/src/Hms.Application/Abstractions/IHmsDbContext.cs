using Hms.Application.Identity;
using Hms.Domain.Hospitals;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Abstractions;

/// <summary>
/// What use cases may do with the database. Implemented by <c>HmsDbContext</c> in
/// Infrastructure. Every hospital-owned set is already filtered to the current hospital.
/// </summary>
public interface IHmsDbContext
{
    DbSet<Hospital> Hospitals { get; }

    DbSet<Department> Departments { get; }

    DbSet<ApplicationUser> Users { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
