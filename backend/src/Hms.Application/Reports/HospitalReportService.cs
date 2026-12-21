using System.Globalization;
using System.Text;
using Hms.Application.Abstractions;
using Hms.Application.Booking;
using Hms.Application.Hospitals;
using Hms.Application.Setup;
using Hms.Domain.Appointments;
using Hms.Domain.Audit;
using Hms.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Hms.Application.Reports;

/// <summary>Reports for management (whole hospital) and managers (their departments only).</summary>
public interface IHospitalReportService
{
    Task<HospitalReport> OverviewAsync(DateOnly? fromDate, DateOnly? toDate, Guid? departmentId, CancellationToken ct = default);

    Task<TodayReport> TodayAsync(CancellationToken ct = default);

    /// <summary>One row per doctor and day, for spreadsheets. Logged as an export.</summary>
    Task<string> OverviewCsvAsync(DateOnly? fromDate, DateOnly? toDate, Guid? departmentId, CancellationToken ct = default);
}

internal sealed class HospitalReportService(
    IHmsDbContext db,
    DepartmentAccess access,
    BookingEngine engine,
    IAuditLog audit,
    TimeProvider clock) : IHospitalReportService
{
    public const int MaxDays = 366;

    /// <summary>The columns a report needs, nothing more (and nothing from visit records).</summary>
    private sealed class Row
    {
        public Guid PatientId { get; init; }
        public Guid DoctorId { get; init; }
        public Guid DepartmentId { get; init; }
        public DateOnly LocalDate { get; init; }
        public AppointmentStatus Status { get; init; }
        public AppointmentSource Source { get; init; }
        public DateTimeOffset StartsAt { get; init; }
        public DateTimeOffset? CheckedInAt { get; init; }
        public DateTimeOffset? StartedAt { get; init; }
        public DateTimeOffset? CompletedAt { get; init; }
        public decimal Fee { get; init; }
        public FeeStatus FeeStatus { get; init; }
    }

    public async Task<HospitalReport> OverviewAsync(DateOnly? fromDate, DateOnly? toDate, Guid? departmentId, CancellationToken ct = default)
    {
        var (from, to) = Range(fromDate, toDate);
        var departments = await DepartmentsInScopeAsync(departmentId, ct);
        var rows = await RowsAsync(from, to, departments, ct);
        var names = await NamesAsync(ct);

        var byDay = new List<DayRow>();
        var grouped = rows.GroupBy(r => r.LocalDate).ToDictionary(g => g.Key, g => g.ToList());
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            byDay.Add(new DayRow(d, Count(grouped.GetValueOrDefault(d) ?? [])));
        }

        var byDepartment = rows.GroupBy(r => r.DepartmentId)
            .Select(g => new DepartmentRow(g.Key, names.Departments.GetValueOrDefault(g.Key, "?"), Count([.. g])))
            .OrderByDescending(r => r.Counts.Total).ToList();
        var byDoctor = rows.GroupBy(r => r.DoctorId)
            .Select(g => new DoctorRow(g.Key, names.Doctors.GetValueOrDefault(g.Key).Name ?? "?", names.Doctors.GetValueOrDefault(g.Key).Department ?? "?",
                Count([.. g]), AverageMinutes(g, r => r.CheckedInAt, r => r.StartedAt), AverageMinutes(g, r => r.StartedAt, r => r.CompletedAt)))
            .OrderByDescending(r => r.Counts.Total).ToList();

        var patientIds = rows.Select(r => r.PatientId).Distinct().ToList();
        var zone = engine.TimeZoneId;
        var fromInstant = HospitalClock.ToUtc(from, TimeOnly.MinValue, zone);
        var toInstant = HospitalClock.ToUtc(to.AddDays(1), TimeOnly.MinValue, zone);
        // Management counts every patient registered in the period; a manager counts those of
        // their departments' patients who were registered in it (their view stays in scope).
        var newPatients = departments is null
            ? await db.Patients.CountAsync(p => p.CreatedAt >= fromInstant && p.CreatedAt < toInstant, ct)
            : await db.Patients.CountAsync(p => patientIds.Contains(p.Id) && p.CreatedAt >= fromInstant && p.CreatedAt < toInstant, ct);

        return new HospitalReport(from, to, departmentId, Count(rows), patientIds.Count, newPatients,
            AverageMinutes(rows, r => r.CheckedInAt, r => r.StartedAt), byDay, byDepartment, byDoctor,
            await FeesAsync(rows, fromInstant, toInstant, departments, ct));
    }

    public async Task<TodayReport> TodayAsync(CancellationToken ct = default)
    {
        var today = engine.Today;
        var departments = await DepartmentsInScopeAsync(null, ct);
        var rows = await RowsAsync(today, today.AddDays(7), departments, ct);
        var names = await NamesAsync(ct);
        var now = clock.GetUtcNow();
        var todays = rows.Where(r => r.LocalDate == today).ToList();
        var doctors = todays.GroupBy(r => r.DoctorId).Select(g =>
        {
            var waiting = g.Where(r => r.Status == AppointmentStatus.CheckedIn).ToList();
            var (name, department) = names.Doctors.GetValueOrDefault(g.Key);
            return new TodayDoctor(g.Key, name ?? "?", department ?? "?",
                g.Count(r => r.Status == AppointmentStatus.Booked),
                waiting.Count,
                g.Count(r => r.Status == AppointmentStatus.InConsultation),
                g.Count(r => r.Status == AppointmentStatus.Completed),
                g.Count(r => r.Status == AppointmentStatus.NoShow),
                AverageMinutes(g, r => r.CheckedInAt, r => r.StartedAt),
                waiting.Count == 0 ? null : (int)waiting.Max(r => (now - r.CheckedInAt!.Value).TotalMinutes));
        }).OrderBy(d => d.Department).ThenBy(d => d.Doctor).ToList();
        var ahead = new List<DayRow>();
        for (var d = today.AddDays(1); d <= today.AddDays(7); d = d.AddDays(1))
        {
            ahead.Add(new DayRow(d, Count([.. rows.Where(r => r.LocalDate == d)])));
        }

        return new TodayReport(today, doctors, doctors.Sum(d => d.Waiting), doctors.Sum(d => d.Seen), doctors.Sum(d => d.NoShows),
            doctors.Sum(d => d.Booked), ahead);
    }

    public async Task<string> OverviewCsvAsync(DateOnly? fromDate, DateOnly? toDate, Guid? departmentId, CancellationToken ct = default)
    {
        var (from, to) = Range(fromDate, toDate);
        var departments = await DepartmentsInScopeAsync(departmentId, ct);
        var rows = await RowsAsync(from, to, departments, ct);
        var names = await NamesAsync(ct);
        var csv = new StringBuilder("date,department,doctor,appointments,completed,no_shows,cancelled,walk_ins,average_wait_minutes,fees_paid\n");
        foreach (var g in rows.GroupBy(r => (r.LocalDate, r.DoctorId)).OrderBy(g => g.Key.LocalDate).ThenBy(g => names.Doctors.GetValueOrDefault(g.Key.DoctorId).Name))
        {
            var c = Count([.. g]);
            var (name, department) = names.Doctors.GetValueOrDefault(g.Key.DoctorId);
            csv.Append(CultureInfo.InvariantCulture, $"{g.Key.LocalDate:yyyy-MM-dd},{Cell(department)},{Cell(name)},{c.Total},{c.Completed},{c.NoShows},{c.Cancelled},{c.WalkIns},")
                .Append(CultureInfo.InvariantCulture, $"{AverageMinutes(g, r => r.CheckedInAt, r => r.StartedAt)},{g.Where(r => r.FeeStatus == FeeStatus.Paid).Sum(r => r.Fee)}\n");
        }

        await audit.RecordAsync(AuditAction.Export, "Report", "overview", new { from, to, departmentId, rows = rows.Count }, ct);
        return csv.ToString();
    }

    /// <summary>
    /// Text cells quoted for CSV, and a leading =, +, - or @ neutralised so a spreadsheet does
    /// not run a name as a formula (CSV injection).
    /// </summary>
    internal static string Cell(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && "=+-@\t\r".Contains(text[0], StringComparison.Ordinal)) text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private (DateOnly From, DateOnly To) Range(DateOnly? fromDate, DateOnly? toDate)
    {
        var to = toDate ?? engine.Today;
        var from = fromDate ?? to.AddDays(-29);
        if (from > to) throw new ValidationException("from", "Choose a start date on or before the end date.");
        if (to.DayNumber - from.DayNumber + 1 > MaxDays) throw new ValidationException("to", $"Choose up to {MaxDays} days at a time.");
        return (from, to);
    }

    /// <summary>Null is "every department" (management with no filter). Managers only ever see their own departments.</summary>
    private async Task<IReadOnlySet<Guid>?> DepartmentsInScopeAsync(Guid? departmentId, CancellationToken ct)
    {
        var managed = await access.ManagedDepartmentsAsync(ct);
        if (departmentId is { } one)
        {
            await access.EnsureCanManageAsync(one, ct);
            return new HashSet<Guid> { one };
        }

        return managed;
    }

    private async Task<List<Row>> RowsAsync(DateOnly from, DateOnly to, IReadOnlySet<Guid>? departments, CancellationToken ct)
    {
        var q = db.Appointments.Where(a => a.LocalDate >= from && a.LocalDate <= to);
        if (departments is not null)
        {
            var ids = departments.ToList();
            q = q.Where(a => ids.Contains(a.DepartmentId));
        }

        return await q.Select(a => new Row
        {
            PatientId = a.PatientId,
            DoctorId = a.DoctorId,
            DepartmentId = a.DepartmentId,
            LocalDate = a.LocalDate,
            Status = a.Status,
            Source = a.Source,
            StartsAt = a.StartsAt,
            CheckedInAt = a.CheckedInAt,
            StartedAt = a.ConsultationStartedAt,
            CompletedAt = a.CompletedAt,
            Fee = a.Fee,
            FeeStatus = a.FeeStatus,
        }).ToListAsync(ct);
    }

    private async Task<FeeSummary> FeesAsync(List<Row> rows, DateTimeOffset fromInstant, DateTimeOffset toInstant, IReadOnlySet<Guid>? departments, CancellationToken ct)
    {
        // Money counts by when it was taken, not by appointment date: that is what the cash drawer shows.
        var q = db.Appointments.Where(a => a.FeeSettledAt >= fromInstant && a.FeeSettledAt < toInstant);
        if (departments is not null)
        {
            var ids = departments.ToList();
            q = q.Where(a => ids.Contains(a.DepartmentId));
        }

        var settled = await q.Select(a => new { a.FeeStatus, a.PaymentMethod, a.Fee }).ToListAsync(ct);
        var paid = settled.Where(s => s.FeeStatus == FeeStatus.Paid && s.PaymentMethod is not null).ToList();
        var waived = settled.Where(s => s.FeeStatus == FeeStatus.Waived).ToList();
        var owed = rows.Where(r => r.FeeStatus == FeeStatus.Unpaid && r.Status == AppointmentStatus.Completed).ToList();
        return new FeeSummary(
            paid.Sum(p => p.Fee),
            [.. paid.GroupBy(p => p.PaymentMethod!.Value).Select(g => new MoneyByMethod(g.Key, g.Count(), g.Sum(p => p.Fee))).OrderBy(m => m.Method)],
            waived.Count, waived.Sum(w => w.Fee), owed.Count, owed.Sum(o => o.Fee));
    }

    private async Task<(Dictionary<Guid, string> Departments, Dictionary<Guid, (string Name, string Department)> Doctors)> NamesAsync(CancellationToken ct)
    {
        var departments = await db.Departments.Select(d => new { d.Id, d.Name }).ToDictionaryAsync(d => d.Id, d => d.Name, ct);
        var doctors = await (from d in db.Doctors
                             join u in db.Users on d.UserId equals u.Id
                             select new { d.Id, u.FullName, d.DepartmentId }).ToListAsync(ct);
        return (departments, doctors.ToDictionary(d => d.Id, d => (d.FullName, departments.GetValueOrDefault(d.DepartmentId, "?"))));
    }

    private static AppointmentCounts Count(IReadOnlyCollection<Row> rows)
    {
        int Of(AppointmentStatus s) => rows.Count(r => r.Status == s);
        var noShows = Of(AppointmentStatus.NoShow);
        var completed = Of(AppointmentStatus.Completed);
        var cancelled = Of(AppointmentStatus.Cancelled);
        // A no-show rate is about appointments that were due to happen: those seen plus those missed.
        var due = completed + noShows;
        return new AppointmentCounts(rows.Count, Of(AppointmentStatus.Booked), Of(AppointmentStatus.CheckedIn), Of(AppointmentStatus.InConsultation),
            completed, cancelled, noShows,
            rows.Count(r => r.Source == AppointmentSource.WalkIn), rows.Count(r => r.Source == AppointmentSource.Online), rows.Count(r => r.Source == AppointmentSource.Desk),
            due == 0 ? null : Math.Round((decimal)noShows / due, 3),
            rows.Count == 0 ? null : Math.Round((decimal)cancelled / rows.Count, 3));
    }

    private static int? AverageMinutes(IEnumerable<Row> rows, Func<Row, DateTimeOffset?> start, Func<Row, DateTimeOffset?> end)
    {
        var spans = rows.Where(r => start(r) is not null && end(r) is not null).Select(r => (end(r)!.Value - start(r)!.Value).TotalMinutes).ToList();
        return spans.Count == 0 ? null : (int)Math.Round(spans.Average());
    }
}
