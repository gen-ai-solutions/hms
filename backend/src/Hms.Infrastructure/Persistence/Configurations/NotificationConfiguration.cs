using Hms.Domain.Hospitals;
using Hms.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hms.Infrastructure.Persistence.Configurations;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Kind).HasConversion<string>().HasMaxLength(40);
        builder.Property(n => n.Channel).HasConversion<string>().HasMaxLength(10);
        builder.Property(n => n.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(n => n.Recipient).HasMaxLength(254).IsRequired();
        builder.Property(n => n.Subject).HasMaxLength(200).IsRequired();
        builder.Property(n => n.Body).HasMaxLength(2_000).IsRequired();
        builder.Property(n => n.LastError).HasMaxLength(300);
        builder.HasOne<Hospital>().WithMany().HasForeignKey(n => n.HospitalId).OnDelete(DeleteBehavior.Restrict);
        // The dispatcher's question: what is due now? Only pending rows are in this index.
        builder.HasIndex(n => n.SendAfter).HasFilter("status = 'Pending'").HasDatabaseName("ix_notifications_due");
        builder.HasIndex(n => n.AppointmentId).HasFilter("appointment_id IS NOT NULL");
        builder.HasIndex(n => new { n.HospitalId, n.CreatedAt });
    }
}
