using Hms.Application.Accounts;
using Hms.Application.Identity;
using Hms.Domain.Appointments;
using Hms.Domain.Audit;
using Hms.Domain.Doctors;
using Hms.Domain.Hospitals;
using Hms.Domain.Patients;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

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

    DbSet<HospitalSettings> HospitalSettings { get; }

    DbSet<Holiday> Holidays { get; }

    DbSet<DepartmentManager> DepartmentManagers { get; }

    DbSet<Doctor> Doctors { get; }

    DbSet<TimeOff> TimeOffs { get; }

    DbSet<Patient> Patients { get; }

    DbSet<Appointment> Appointments { get; }

    DbSet<Domain.Visits.Visit> Visits { get; }

    DbSet<Domain.Notifications.Notification> Notifications { get; }

    DbSet<AuditEntry> AuditEntries { get; }

    DbSet<PasswordResetCode> PasswordResetCodes { get; }

    /// <summary>For transactions spanning several saves (for example account plus patient record).</summary>
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
