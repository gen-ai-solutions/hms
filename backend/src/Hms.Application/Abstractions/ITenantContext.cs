namespace Hms.Application.Abstractions;

/// <summary>Whose data the current unit of work may touch.</summary>
public enum TenantScope
{
    /// <summary>Nothing resolved yet. Hospital-owned data is invisible.</summary>
    None,

    /// <summary>One hospital. Only that hospital's rows are visible.</summary>
    Hospital,

    /// <summary>The platform owner's area. Hospital-owned data is invisible; platform users are visible.</summary>
    Platform,

    /// <summary>Trusted background work (startup seeding, scheduled jobs, platform-wide counts).
    /// Sees every hospital. Only code, never a request, can enter this scope.</summary>
    System,
}

/// <summary>A cached summary of a hospital, enough to scope a request.</summary>
public sealed record HospitalSnapshot(Guid Id, string Slug, string Name, Domain.Hospitals.HospitalStatus Status, string TimeZoneId);

/// <summary>
/// The hospital (tenant) the current request or job works in. Set once per request by
/// the tenant middleware, read by EF Core's query filter and by the database connection
/// interceptor that sets PostgreSQL's row-level security variables.
/// </summary>
public interface ITenantContext
{
    TenantScope Scope { get; }

    /// <summary>Set only when <see cref="Scope"/> is <see cref="TenantScope.Hospital"/>.</summary>
    Guid? HospitalId { get; }

    HospitalSnapshot? Hospital { get; }

    /// <summary>True when every hospital's data is visible (trusted background work only).</summary>
    bool IsSystem => Scope == TenantScope.System;

    /// <summary>The hospital id, or throws when no hospital is in scope.</summary>
    Guid RequiredHospitalId => HospitalId ?? throw new InvalidOperationException("No hospital is in scope.");

    void UseHospital(HospitalSnapshot hospital);

    void UsePlatform();

    void UseSystem();
}
