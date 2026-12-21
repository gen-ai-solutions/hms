using Hms.Application.Abstractions;

namespace Hms.Infrastructure.Tenancy;

/// <summary>Scoped (one per request or job) holder of the current tenant scope.</summary>
internal sealed class TenantContext : ITenantContext
{
    public TenantScope Scope { get; private set; } = TenantScope.None;

    public Guid? HospitalId => Hospital?.Id;

    public HospitalSnapshot? Hospital { get; private set; }

    public void UseHospital(HospitalSnapshot hospital)
    {
        ArgumentNullException.ThrowIfNull(hospital);
        // A scope is chosen once. Switching hospital mid-request would make data from
        // two hospitals meet in one unit of work, so it is refused outright.
        if (Scope == TenantScope.Hospital && Hospital!.Id != hospital.Id)
        {
            throw new InvalidOperationException("The hospital scope cannot change within one request.");
        }

        Hospital = hospital;
        Scope = TenantScope.Hospital;
    }

    public void UsePlatform()
    {
        Hospital = null;
        Scope = TenantScope.Platform;
    }

    public void UseSystem()
    {
        Hospital = null;
        Scope = TenantScope.System;
    }
}
