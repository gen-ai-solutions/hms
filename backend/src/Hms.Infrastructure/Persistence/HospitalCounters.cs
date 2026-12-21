using Hms.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Hms.Infrastructure.Persistence;

/// <summary>
/// Hands out per-hospital running numbers with one atomic statement:
/// <c>INSERT ... ON CONFLICT DO UPDATE SET value = value + 1 RETURNING value</c>.
/// </summary>
/// <remarks>
/// The update takes a row lock, so two concurrent callers are serialised and never get
/// the same number. When the caller is inside a transaction (registration is), the lock
/// is held until commit and a rollback returns the number: numbers have no gaps from
/// failed registrations. A plain sequence would be faster but is global, not per
/// hospital, and leaves gaps.
/// </remarks>
internal sealed class HospitalCounters(HmsDbContext db, ITenantContext tenant) : IHospitalCounters
{
    public async Task<long> NextAsync(string counter, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(counter);
        var hospitalId = tenant.RequiredHospitalId;
        var values = await db.Database.SqlQuery<long>($"""
            INSERT INTO hospital_counters (hospital_id, name, value) VALUES ({hospitalId}, {counter}, 1)
            ON CONFLICT (hospital_id, name) DO UPDATE SET value = hospital_counters.value + 1
            RETURNING value AS "Value"
            """).ToListAsync(ct);
        return values[0];
    }
}
