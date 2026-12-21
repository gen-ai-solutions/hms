using System.Text.Json;
using Hms.Application.Accounts;
using Hms.Application.Identity;
using Hms.Domain.Audit;
using Hms.Domain.Hospitals;
using Hms.Domain.Patients;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hms.Infrastructure.Persistence.Configurations;

internal static class JsonColumn
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)!;
}

internal sealed class PatientConfiguration : IEntityTypeConfiguration<Patient>
{
    public void Configure(EntityTypeBuilder<Patient> builder)
    {
        builder.ToTable("patients");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.MedicalRecordNumber).HasMaxLength(20).IsRequired();
        builder.Property(p => p.FullName).HasMaxLength(120).IsRequired();
        builder.Property(p => p.Phone).HasMaxLength(20).IsRequired();
        builder.Property(p => p.Email).HasMaxLength(254);
        builder.Property(p => p.Sex).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.BloodGroup).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.NationalIdEncrypted).HasMaxLength(1000);
        builder.Property(p => p.NationalIdLast4).HasMaxLength(4);

        // Allergies and the emergency contact are small, always read with the patient and
        // never queried on their own, so they are JSON columns rather than extra tables.
        // The comparers make EF notice when the list or contact changes.
        builder.Property<List<PatientAllergy>>("_allergies")
            .HasColumnName("allergies")
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonColumn.Write(v),
                v => JsonColumn.Read<List<PatientAllergy>>(v),
                new ValueComparer<List<PatientAllergy>>(
                    (a, b) => (a == null && b == null) || (a != null && b != null && a.SequenceEqual(b)),
                    v => v.Aggregate(0, (h, x) => HashCode.Combine(h, x.GetHashCode())),
                    v => v.ToList()))
            .IsRequired();
        builder.Ignore(p => p.Allergies);
        builder.Property(p => p.EmergencyContact)
            .HasColumnType("jsonb")
            .HasConversion(
                v => v == null ? null : JsonColumn.Write(v),
                v => v == null ? null : JsonColumn.Read<EmergencyContact>(v));

        builder.HasOne<Hospital>().WithMany().HasForeignKey(p => p.HospitalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.HospitalId, p.MedicalRecordNumber }).IsUnique();
        builder.HasIndex(p => new { p.HospitalId, p.Phone });
        builder.HasIndex(p => new { p.UserId, p.FullName });
        // At most one "myself" record per account.
        builder.HasIndex(p => p.UserId).IsUnique().HasFilter("is_account_holder").HasDatabaseName("ix_patients_one_account_holder");
    }
}

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_log");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).UseIdentityAlwaysColumn();
        builder.Property(e => e.UserName).HasMaxLength(120);
        builder.Property(e => e.UserRole).HasMaxLength(20);
        builder.Property(e => e.Action).HasConversion<string>().HasMaxLength(30);
        builder.Property(e => e.EntityType).HasMaxLength(60).IsRequired();
        builder.Property(e => e.EntityId).HasMaxLength(64);
        builder.Property(e => e.Details).HasColumnType("jsonb");
        builder.Property(e => e.IpAddress).HasMaxLength(64);
        builder.Property(e => e.TraceId).HasMaxLength(64);
        // No foreign keys on purpose: the log must outlive whatever it describes.
        builder.HasIndex(e => new { e.HospitalId, e.OccurredAt });
        builder.HasIndex(e => new { e.HospitalId, e.EntityType, e.EntityId });
        builder.HasIndex(e => new { e.HospitalId, e.UserId });
    }
}

internal sealed class PasswordResetCodeConfiguration : IEntityTypeConfiguration<PasswordResetCode>
{
    public void Configure(EntityTypeBuilder<PasswordResetCode> builder)
    {
        builder.ToTable("password_reset_codes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.CodeHash).HasMaxLength(100).IsRequired();
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => new { c.UserId, c.CreatedAt });
    }
}

internal sealed class HospitalCounterConfiguration : IEntityTypeConfiguration<HospitalCounter>
{
    public void Configure(EntityTypeBuilder<HospitalCounter> builder)
    {
        builder.ToTable("hospital_counters");
        builder.HasKey(c => new { c.HospitalId, c.Name });
        builder.Property(c => c.Name).HasMaxLength(60);
        builder.HasOne<Hospital>().WithMany().HasForeignKey(c => c.HospitalId).OnDelete(DeleteBehavior.Restrict);
    }
}
