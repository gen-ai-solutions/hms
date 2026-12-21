using System.Linq.Expressions;
using Hms.Application.Abstractions;
using Hms.Application.Accounts;
using Hms.Application.Identity;
using Hms.Domain.Appointments;
using Hms.Domain.Audit;
using Hms.Domain.Common;
using Hms.Domain.Doctors;
using Hms.Domain.Hospitals;
using Hms.Domain.Patients;
using Hms.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Hms.Infrastructure.Persistence;

/// <summary>
/// The single EF Core unit of work for the hospital database.
/// </summary>
/// <remarks>
/// <para><b>Hospital isolation, first lock.</b> Every entity implementing
/// <see cref="IHospitalOwned"/> gets a global query filter: rows are visible only when they
/// belong to the hospital in <see cref="ITenantContext"/>. With no hospital in scope the
/// filter matches nothing, so a forgotten scope fails closed (empty results), never open.
/// The filter reads the tenant field at query time, not when the model is built.</para>
/// <para><b>Second lock.</b> PostgreSQL row-level security enforces the same rule in the
/// database (see <see cref="TenantConnectionInterceptor"/> and the migrations).</para>
/// <para>New hospital-owned rows get their hospital id stamped in <see cref="SaveChangesAsync(CancellationToken)"/>;
/// writing a row for another hospital throws.</para>
/// </remarks>
public sealed class HmsDbContext(DbContextOptions<HmsDbContext> options, ITenantContext tenant)
    : IdentityUserContext<ApplicationUser, Guid>(options), IHmsDbContext, IDataProtectionKeyContext
{
    // Read by the query filters on every query (EF parameterises instance members of the context).
    private Guid? CurrentHospitalId => tenant.HospitalId;

    private bool IsSystemScope => tenant.Scope == TenantScope.System;

    public DbSet<Hospital> Hospitals => Set<Hospital>();

    public DbSet<Department> Departments => Set<Department>();

    DbSet<ApplicationUser> IHmsDbContext.Users => Users;

    public DbSet<HospitalSettings> HospitalSettings => Set<HospitalSettings>();

    public DbSet<Holiday> Holidays => Set<Holiday>();

    public DbSet<DepartmentManager> DepartmentManagers => Set<DepartmentManager>();

    public DbSet<Doctor> Doctors => Set<Doctor>();

    public DbSet<TimeOff> TimeOffs => Set<TimeOff>();

    public DbSet<Patient> Patients => Set<Patient>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<Domain.Visits.Visit> Visits => Set<Domain.Visits.Visit>();

    public DbSet<Domain.Notifications.Notification> Notifications => Set<Domain.Notifications.Notification>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();

    public DbSet<HospitalCounter> HospitalCounters => Set<HospitalCounter>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Identity's own tables first, then our names and columns on top.
        base.OnModelCreating(builder);

        // Every IEntityTypeConfiguration in this assembly is applied, so adding a table
        // never means editing this method.
        builder.ApplyConfigurationsFromAssembly(typeof(HmsDbContext).Assembly);

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(IHospitalOwned).IsAssignableFrom(entityType.ClrType) && entityType.BaseType is null)
            {
                builder.Entity(entityType.ClrType).HasQueryFilter(HospitalFilter(entityType.ClrType));
            }
        }

        // Users: hospital users are visible in their hospital; the platform owner (no
        // hospital) only in the platform scope, where CurrentHospitalId is null.
        builder.Entity<ApplicationUser>().HasQueryFilter(u => IsSystemScope || u.HospitalId == CurrentHospitalId);

        // Audit entries: hospital entries in their hospital, platform entries (no hospital) in the platform scope.
        builder.Entity<AuditEntry>().HasQueryFilter(e => IsSystemScope || e.HospitalId == CurrentHospitalId);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        StampAndGuardHospitalIds();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampAndGuardHospitalIds();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampAndGuardHospitalIds();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// New hospital-owned rows take the current hospital's id. A row that would end up in a
    /// different hospital than the one in scope stops the whole save.
    /// </summary>
    private void StampAndGuardHospitalIds()
    {
        foreach (var entry in ChangeTracker.Entries<IHospitalOwned>())
        {
            var property = entry.Property(nameof(IHospitalOwned.HospitalId));
            var hospitalId = (Guid)property.CurrentValue!;

            if (entry.State == EntityState.Added && hospitalId == Guid.Empty)
            {
                property.CurrentValue = tenant.HospitalId
                    ?? throw new InvalidOperationException(
                        $"Cannot save a new {entry.Metadata.ClrType.Name}: no hospital is in scope.");
                continue;
            }

            if (entry.State is EntityState.Added or EntityState.Modified
                && !IsSystemScope && hospitalId != tenant.HospitalId)
            {
                throw new InvalidOperationException(
                    $"Refusing to save a {entry.Metadata.ClrType.Name} that belongs to another hospital.");
            }

            if (entry.State == EntityState.Modified && property.IsModified)
            {
                throw new InvalidOperationException("A record cannot be moved to another hospital.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<ApplicationUser>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified
                && !IsSystemScope && entry.Entity.HospitalId != tenant.HospitalId)
            {
                throw new InvalidOperationException("Refusing to save a user that belongs to another hospital.");
            }
        }
    }

    private LambdaExpression HospitalFilter(Type entityType)
    {
        // Builds: e => IsSystemScope || ((IHospitalOwned)e).HospitalId == CurrentHospitalId
        var parameter = Expression.Parameter(entityType, "e");
        var hospitalId = Expression.Convert(
            Expression.Property(Expression.Convert(parameter, typeof(IHospitalOwned)), nameof(IHospitalOwned.HospitalId)),
            typeof(Guid?));
        var context = Expression.Constant(this);
        var current = Expression.Property(context, nameof(CurrentHospitalId));
        var system = Expression.Property(context, nameof(IsSystemScope));
        var body = Expression.OrElse(system, Expression.Equal(hospitalId, current));
        return Expression.Lambda(body, parameter);
    }
}
