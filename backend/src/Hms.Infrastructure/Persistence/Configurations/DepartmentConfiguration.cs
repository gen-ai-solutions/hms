using Hms.Domain.Hospitals;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hms.Infrastructure.Persistence.Configurations;

internal sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("departments");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Name).HasMaxLength(100).IsRequired();
        builder.Property(d => d.Description).HasMaxLength(500);
        builder.HasOne<Hospital>().WithMany().HasForeignKey(d => d.HospitalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => new { d.HospitalId, d.Name }).IsUnique();
        // Null means "same as the hospital".
        builder.Property<List<Hms.Domain.Scheduling.TimeRange>?>("_openingHours")
            .HasColumnName("opening_hours")
            .HasColumnType("jsonb")
            .HasConversion(
                v => v == null ? null : JsonColumn.Write(v),
                v => v == null ? null : JsonColumn.Read<List<Hms.Domain.Scheduling.TimeRange>>(v),
                new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<Hms.Domain.Scheduling.TimeRange>?>(
                    (a, b) => (a == null && b == null) || (a != null && b != null && a.SequenceEqual(b)),
                    v => v == null ? 0 : v.Aggregate(0, (h, x) => HashCode.Combine(h, x.GetHashCode())),
                    v => v == null ? null : v.ToList()));
        builder.Ignore(d => d.OpeningHours);
        builder.Property(d => d.Version).IsRowVersion();
    }
}
