using Hms.Application.Identity;
using Hms.Domain.Doctors;
using Hms.Domain.Hospitals;
using Hms.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hms.Infrastructure.Persistence.Configurations;

/// <summary>Weekly hours are small, always read with their owner and never queried alone: a jsonb list.</summary>
internal static class WeeklyHoursColumn
{
    public static readonly ValueComparer<List<TimeRange>> Comparer = new(
        (a, b) => (a == null && b == null) || (a != null && b != null && a.SequenceEqual(b)),
        v => v.Aggregate(0, (h, x) => HashCode.Combine(h, x.GetHashCode())),
        v => v.ToList());

    public static PropertyBuilder<List<TimeRange>> Required<T>(EntityTypeBuilder<T> builder, string field, string column)
        where T : class =>
        builder.Property<List<TimeRange>>(field)
            .HasColumnName(column)
            .HasColumnType("jsonb")
            .HasConversion(v => JsonColumn.Write(v), v => JsonColumn.Read<List<TimeRange>>(v), Comparer)
            .IsRequired();
}

internal sealed class HospitalSettingsConfiguration : IEntityTypeConfiguration<HospitalSettings>
{
    public void Configure(EntityTypeBuilder<HospitalSettings> builder)
    {
        builder.ToTable("hospital_settings");
        builder.HasKey(s => s.Id);
        builder.HasIndex(s => s.HospitalId).IsUnique();
        builder.HasOne<Hospital>().WithMany().HasForeignKey(s => s.HospitalId).OnDelete(DeleteBehavior.Restrict);
        WeeklyHoursColumn.Required(builder, "_openingHours", "opening_hours");
        builder.Ignore(s => s.OpeningHours);
        builder.Ignore(s => s.HoursLimit);
        builder.Property(s => s.Version).IsRowVersion();
    }
}

internal sealed class HolidayConfiguration : IEntityTypeConfiguration<Holiday>
{
    public void Configure(EntityTypeBuilder<Holiday> builder)
    {
        builder.ToTable("holidays");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Name).HasMaxLength(100).IsRequired();
        builder.HasOne<Hospital>().WithMany().HasForeignKey(h => h.HospitalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(h => new { h.HospitalId, h.Date }).IsUnique();
    }
}

internal sealed class DepartmentManagerConfiguration : IEntityTypeConfiguration<DepartmentManager>
{
    public void Configure(EntityTypeBuilder<DepartmentManager> builder)
    {
        builder.ToTable("department_managers");
        builder.HasKey(m => new { m.DepartmentId, m.UserId });
        builder.HasOne<Department>().WithMany().HasForeignKey(m => m.DepartmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(m => m.UserId);
    }
}

internal sealed class DoctorConfiguration : IEntityTypeConfiguration<Doctor>
{
    public void Configure(EntityTypeBuilder<Doctor> builder)
    {
        builder.ToTable("doctors");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Specialty).HasMaxLength(100).IsRequired();
        builder.Property(d => d.Qualifications).HasMaxLength(200);
        builder.Property(d => d.RegistrationNumber).HasMaxLength(30).IsRequired();
        builder.Property(d => d.ConsultationFee).HasPrecision(10, 0);
        builder.Property(d => d.Bio).HasMaxLength(1000);
        WeeklyHoursColumn.Required(builder, "_schedule", "schedule");
        builder.Ignore(d => d.Schedule);
        builder.Property(d => d.Version).IsRowVersion();
        builder.HasOne<Hospital>().WithMany().HasForeignKey(d => d.HospitalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Department>().WithMany().HasForeignKey(d => d.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => d.UserId).IsUnique();
        builder.HasIndex(d => new { d.HospitalId, d.RegistrationNumber }).IsUnique();
        builder.HasIndex(d => d.DepartmentId);
    }
}

internal sealed class TimeOffConfiguration : IEntityTypeConfiguration<TimeOff>
{
    public void Configure(EntityTypeBuilder<TimeOff> builder)
    {
        builder.ToTable("time_off");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Reason).HasMaxLength(300);
        builder.Property(t => t.DecisionNote).HasMaxLength(300);
        builder.Property(t => t.Version).IsRowVersion();
        builder.Ignore(t => t.IsLive);
        builder.HasOne<Doctor>().WithMany().HasForeignKey(t => t.DoctorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(t => new { t.DoctorId, t.StartsAt });
        builder.HasIndex(t => new { t.HospitalId, t.Status });
    }
}
