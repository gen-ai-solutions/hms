using Hms.Application.Reports;
using Hms.Domain.Hospitals;

namespace Hms.UnitTests.Application;

public sealed class ReportRulesTests
{
    [Theory]
    [InlineData("Dr Ayesha Malik", "\"Dr Ayesha Malik\"")]
    [InlineData("Said \"hello\"", "\"Said \"\"hello\"\"\"")]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("+92 300", "\"'+92 300\"")]
    [InlineData("-5", "\"'-5\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("", "\"\"")]
    [InlineData(null, "\"\"")]
    public void Csv_cells_are_quoted_and_never_run_as_formulas(string? value, string expected) =>
        Assert.Equal(expected, HospitalReportService.Cell(value));

    [Theory]
    [InlineData(0, 10, 0.0)]
    [InlineData(8, 10, 0.8)]
    [InlineData(1, 3, 0.333)]
    [InlineData(12, 10, 1.2)]
    public void Share_is_used_over_limit(int used, int limit, double expected) =>
        Assert.Equal((decimal)expected, PlatformReportService.Share(used, limit));

    [Fact]
    public void A_missing_or_zero_limit_has_no_share() =>
        Assert.Equal([null, null], new[] { PlatformReportService.Share(5, null), PlatformReportService.Share(5, 0) });

    [Theory]
    [InlineData(79, 100, 1, 10, 1, 10, false)]
    [InlineData(80, 100, 1, 10, 1, 10, true)]
    [InlineData(0, null, 8, 10, 0, null, true)]
    [InlineData(0, null, 0, null, 4, 5, true)]
    [InlineData(500, null, 50, null, 20, null, false)]
    public void A_hospital_is_near_its_limits_from_80_percent_of_any_one(
        int appointments, int? maxAppointments, int staff, int? maxStaff, int doctors, int? maxDoctors, bool near)
    {
        var row = new PlatformHospitalRow(Guid.NewGuid(), "H", "h", HospitalStatus.Active, HospitalPlan.Basic,
            staff, maxStaff, doctors, maxDoctors, 0, appointments, maxAppointments, null, null);
        Assert.Equal(near, PlatformReportService.IsNearLimit(row));
    }
}
