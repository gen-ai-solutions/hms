using System.Text;
using Hms.Api.Security;
using Hms.Application.Reports;

namespace Hms.Api.Endpoints;

/// <summary>Stage 8: reports for management (whole hospital) and managers (their departments).</summary>
public static class HospitalReportEndpoints
{
    public static RouteGroupBuilder MapHospitalReportEndpoints(this RouteGroupBuilder hospital)
    {
        ArgumentNullException.ThrowIfNull(hospital);
        var reports = hospital.MapGroup("/reports").WithTags("Hospital: reports").RequireAuthorization(Policies.Desk);
        reports.MapGet("/overview", (DateOnly? from, DateOnly? to, Guid? departmentId, IHospitalReportService service, CancellationToken ct) =>
                service.OverviewAsync(from, to, departmentId, ct))
            .WithName("ReportOverview")
            .WithDescription("Appointments, waiting times and fees for a period (default: the last 30 days, up to 366). Counts only, never clinical notes.");
        reports.MapGet("/today", (IHospitalReportService service, CancellationToken ct) => service.TodayAsync(ct))
            .WithName("ReportToday");
        reports.MapGet("/overview.csv", async (DateOnly? from, DateOnly? to, Guid? departmentId, IHospitalReportService service, CancellationToken ct) =>
            {
                var csv = await service.OverviewCsvAsync(from, to, departmentId, ct);
                // A byte order mark so Excel opens Urdu names correctly.
                var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
                return Results.File(bytes, "text/csv; charset=utf-8", "appointments-report.csv");
            })
            .WithName("ReportOverviewCsv");
        return hospital;
    }
}
