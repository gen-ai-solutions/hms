using Hms.Domain.Appointments;
using Hms.Domain.Doctors;
using Hms.Domain.Hospitals;
using Hms.Domain.Patients;
using Hms.Domain.Visits;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hms.Infrastructure.Persistence.Configurations;

internal sealed class VisitConfiguration : IEntityTypeConfiguration<Visit>
{
    public void Configure(EntityTypeBuilder<Visit> builder)
    {
        builder.ToTable("visits");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(v => v.ChiefComplaint).HasMaxLength(500);
        builder.Property(v => v.ClinicalNotes).HasMaxLength(10_000);
        builder.Property(v => v.AdviceToPatient).HasMaxLength(2_000);
        builder.Property(v => v.FollowUpNote).HasMaxLength(300);
        builder.Property(v => v.Version).IsRowVersion();

        // A visit's parts are always read and written with the visit, so they are JSON columns.
        // Reports can still reach inside with jsonb_array_elements (see ADR-0038).
        builder.Property(v => v.Vitals)
            .HasColumnType("jsonb")
            .HasConversion(v => v == null ? null : JsonColumn.Write(v), v => v == null ? null : JsonColumn.Read<Vitals>(v));
        List(builder.Property<List<Diagnosis>>("_diagnoses").HasColumnName("diagnoses"));
        List(builder.Property<List<PrescriptionLine>>("_prescription").HasColumnName("prescription"));
        List(builder.Property<List<Addendum>>("_addenda").HasColumnName("addenda"));
        builder.Ignore(v => v.Diagnoses);
        builder.Ignore(v => v.Prescription);
        builder.Ignore(v => v.Addenda);

        builder.HasOne<Hospital>().WithMany().HasForeignKey(v => v.HospitalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Appointment>().WithMany().HasForeignKey(v => v.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(v => v.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Doctor>().WithMany().HasForeignKey(v => v.DoctorId).OnDelete(DeleteBehavior.Restrict);
        // One visit per appointment; history and follow-ups read by patient and by due date.
        builder.HasIndex(v => v.AppointmentId).IsUnique();
        builder.HasIndex(v => new { v.PatientId, v.CreatedAt });
        builder.HasIndex(v => new { v.HospitalId, v.FollowUpDate }).HasFilter("follow_up_date IS NOT NULL");
    }

    private static void List<T>(PropertyBuilder<List<T>> property) => property
        .HasColumnType("jsonb")
        .HasConversion(
            v => JsonColumn.Write(v),
            v => JsonColumn.Read<List<T>>(v),
            new ValueComparer<List<T>>(
                (a, b) => (a == null && b == null) || (a != null && b != null && a.SequenceEqual(b)),
                v => v.Aggregate(0, (h, x) => HashCode.Combine(h, x == null ? 0 : x.GetHashCode())),
                v => v.ToList()))
        .IsRequired();
}
