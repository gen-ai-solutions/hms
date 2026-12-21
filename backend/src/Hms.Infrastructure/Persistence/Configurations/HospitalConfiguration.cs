using Hms.Domain.Hospitals;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hms.Infrastructure.Persistence.Configurations;

internal sealed class HospitalConfiguration : IEntityTypeConfiguration<Hospital>
{
    public void Configure(EntityTypeBuilder<Hospital> builder)
    {
        builder.ToTable("hospitals");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Name).HasMaxLength(120).IsRequired();
        builder.Property(h => h.Slug).HasMaxLength(40).IsRequired();
        builder.HasIndex(h => h.Slug).IsUnique();
        builder.Property(h => h.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(h => h.Plan).HasConversion<string>().HasMaxLength(20);
        builder.Property(h => h.TimeZoneId).HasMaxLength(64).IsRequired();
        builder.Property(h => h.ContactPhone).HasMaxLength(20);
        builder.Property(h => h.ContactEmail).HasMaxLength(254);
        builder.Property(h => h.Address).HasMaxLength(300);
        builder.Property(h => h.City).HasMaxLength(100);

        // Stored as limits_max_doctors, limits_max_staff, limits_max_monthly_appointments.
        builder.ComplexProperty(h => h.Limits, limits =>
        {
            limits.Property(l => l.MaxDoctors).HasColumnName("limits_max_doctors");
            limits.Property(l => l.MaxStaff).HasColumnName("limits_max_staff");
            limits.Property(l => l.MaxMonthlyAppointments).HasColumnName("limits_max_monthly_appointments");
        });

        // PostgreSQL's xmin system column as the concurrency token.
        builder.Property(h => h.Version).IsRowVersion();
    }
}
