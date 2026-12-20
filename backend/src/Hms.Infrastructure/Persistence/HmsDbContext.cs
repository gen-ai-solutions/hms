using Microsoft.EntityFrameworkCore;

namespace Hms.Infrastructure.Persistence;

/// <summary>
/// The single EF Core unit of work for the hospital database.
/// </summary>
/// <remarks>
/// Stage 0 has no tables yet; they arrive with the stages that need them
/// (hospitals in Stage 1, users in Stage 2, and so on). Each table gets its own
/// <see cref="IEntityTypeConfiguration{TEntity}"/> class in this folder, picked up
/// automatically by <see cref="OnModelCreating"/>.
/// Stage 1 adds the hospital filter that every query goes through.
/// </remarks>
public sealed class HmsDbContext(DbContextOptions<HmsDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        // Every IEntityTypeConfiguration in this assembly is applied, so adding a table
        // never means editing this method.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HmsDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
