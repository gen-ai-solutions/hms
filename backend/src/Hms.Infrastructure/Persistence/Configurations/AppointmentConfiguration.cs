using Hms.Application.Identity;
using Hms.Domain.Appointments;
using Hms.Domain.Doctors;
using Hms.Domain.Hospitals;
using Hms.Domain.Patients;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hms.Infrastructure.Persistence.Configurations;

internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("appointments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Source).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.FeeStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Fee).HasPrecision(10, 0);
        builder.Property(a => a.Reason).HasMaxLength(300);
        builder.Property(a => a.CancellationReason).HasMaxLength(300);
        builder.Property(a => a.PaymentMethod).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.ReceiptNumber).HasMaxLength(20);
        builder.Property(a => a.FeeNote).HasMaxLength(300);
        builder.Property(a => a.Version).IsRowVersion();
        builder.Ignore(a => a.IsActive);
        builder.HasOne<Hospital>().WithMany().HasForeignKey(a => a.HospitalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Doctor>().WithMany().HasForeignKey(a => a.DoctorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Department>().WithMany().HasForeignKey(a => a.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.BookedBy).OnDelete(DeleteBehavior.Restrict);
        // Day lists and reports read by hospital and day; a doctor's day and a patient's history are the other paths.
        builder.HasIndex(a => new { a.HospitalId, a.LocalDate });
        builder.HasIndex(a => new { a.DoctorId, a.StartsAt });
        builder.HasIndex(a => new { a.PatientId, a.StartsAt });
        // One token number per doctor per day, given in arrival order.
        builder.HasIndex(a => new { a.DoctorId, a.LocalDate, a.TokenNumber }).IsUnique().HasFilter("token_number IS NOT NULL");
        // A doctor sees one patient at a time: the database refuses a second "in consultation".
        builder.HasIndex(a => a.DoctorId).IsUnique().HasFilter("status = 'InConsultation'").HasDatabaseName("ux_appointments_one_consultation_per_doctor");
        builder.HasIndex(a => new { a.HospitalId, a.ReceiptNumber }).IsUnique().HasFilter("receipt_number IS NOT NULL");
        // The no-double-booking exclusion constraints are added in the migration (EF cannot model them).
    }
}
