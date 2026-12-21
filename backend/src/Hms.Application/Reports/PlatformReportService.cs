using Hms.Application.Abstractions;
using Hms.Application.Hospitals;
using Hms.Domain.Appointments;
using Hms.Domain.Hospitals;
using Hms.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Reports;

/// <summary>The platform owner's dashboard: every hospital's usage against its plan, as counts only.</summary>
public interface IPlatformReportService
{
    Task<PlatformReport> OverviewAsync(CancellationToken ct = default);
}

internal sealed class PlatformReportService(IHmsDbContext db, ITenantContext tenant, TimeProvider clock) : IPlatformReportService
{
    /// <summary>A hospital shows under "near limits" from this share of any plan limit.</summary>
    public const decimal NearLimitShare = 0.8m;

    private static readonly UserRole[] StaffRoles = [UserRole.Management, UserRole.Manager, UserRole.Doctor];

    public async Task<PlatformReport> OverviewAsync(CancellationToken ct = default)
    {
        var hospitals = await db.Hospitals.Where(h => h.Status != HospitalStatus.Removed)
            .Select(h => new { h.Id, h.Name, h.Slug, h.Status, h.Plan, h.Limits, h.TimeZoneId })
            .OrderBy(h => h.Name).ToListAsync(ct);

        // The platform owner never reads hospital records, but usage needs counts across every
        // hospital. The scope is widened to "system" for these few aggregate queries only, and
        // nothing below selects a name, phone number or note: only ids, dates and counts.
        tenant.UseSystem();

        // Each hospital's month is its own local calendar month (the same one the plan limit counts).
        var months = hospitals.ToDictionary(h => h.Id, h =>
        {
            var today = HospitalClock.Today(clock, h.TimeZoneId);
            var first = new DateOnly(today.Year, today.Month, 1);
            return (LastMonth: first.AddMonths(-1), First: first, Next: first.AddMonths(1));
        });
        var earliest = months.Count == 0 ? DateOnly.MinValue : months.Values.Min(m => m.LastMonth);
        var perDay = await db.Appointments
            .Where(a => a.LocalDate >= earliest && a.Status != AppointmentStatus.Cancelled)
            .GroupBy(a => new { a.HospitalId, a.LocalDate })
            .Select(g => new { g.Key.HospitalId, g.Key.LocalDate, Count = g.Count() })
            .ToListAsync(ct);
        var staff = await db.Users.Where(u => u.HospitalId != null && StaffRoles.Contains(u.Role))
            .GroupBy(u => u.HospitalId!.Value)
            .Select(g => new
            {
                HospitalId = g.Key,
                Active = g.Count(u => u.IsActive),
                Doctors = g.Count(u => u.IsActive && u.Role == UserRole.Doctor),
                LastLogin = g.Max(u => u.LastLoginAt),
            })
            .ToDictionaryAsync(s => s.HospitalId, ct);
        var patients = await db.Patients.GroupBy(p => p.HospitalId)
            .Select(g => new { HospitalId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(p => p.HospitalId, p => p.Count, ct);

        var rows = new List<PlatformHospitalRow>();
        var lastMonthTotal = 0;
        foreach (var h in hospitals)
        {
            var m = months[h.Id];
            var mine = perDay.Where(d => d.HospitalId == h.Id).ToList();
            var thisMonth = mine.Where(d => d.LocalDate >= m.First && d.LocalDate < m.Next).Sum(d => d.Count);
            lastMonthTotal += mine.Where(d => d.LocalDate >= m.LastMonth && d.LocalDate < m.First).Sum(d => d.Count);
            var s = staff.GetValueOrDefault(h.Id);
            rows.Add(new PlatformHospitalRow(h.Id, h.Name, h.Slug, h.Status, h.Plan,
                s?.Active ?? 0, h.Limits.MaxStaff, s?.Doctors ?? 0, h.Limits.MaxDoctors,
                patients.GetValueOrDefault(h.Id), thisMonth, h.Limits.MaxMonthlyAppointments,
                Share(thisMonth, h.Limits.MaxMonthlyAppointments), s?.LastLogin));
        }

        var near = rows.Where(IsNearLimit)
            .OrderByDescending(r => new[] { Share(r.AppointmentsThisMonth, r.MaxMonthlyAppointments), Share(r.ActiveStaff, r.MaxStaff), Share(r.ActiveDoctors, r.MaxDoctors) }.Max())
            .ToList();
        return new PlatformReport(rows.Count, rows.Count(r => r.Status == HospitalStatus.Active), rows.Sum(r => r.Patients),
            rows.Sum(r => r.AppointmentsThisMonth), lastMonthTotal, rows, near);
    }

    internal static bool IsNearLimit(PlatformHospitalRow r) =>
        Share(r.AppointmentsThisMonth, r.MaxMonthlyAppointments) >= NearLimitShare
        || Share(r.ActiveStaff, r.MaxStaff) >= NearLimitShare
        || Share(r.ActiveDoctors, r.MaxDoctors) >= NearLimitShare;

    /// <summary>Used share of a limit, rounded to three places; null when the plan has no limit (or a limit of zero).</summary>
    internal static decimal? Share(int used, int? limit) =>
        limit is > 0 ? Math.Round((decimal)used / limit.Value, 3) : null;
}
