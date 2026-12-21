namespace Hms.Domain.Hospitals;

/// <summary>The commercial plan a hospital is on. Each plan comes with default limits.</summary>
public enum HospitalPlan
{
    Basic,
    Standard,
    Premium,
}

/// <summary>
/// Usage limits for a hospital. The platform owner can override the plan's defaults
/// for one hospital (for example a pilot customer). <c>null</c> means unlimited.
/// </summary>
/// <param name="MaxDoctors">Active doctor profiles allowed.</param>
/// <param name="MaxStaff">Active staff accounts allowed (management, managers, doctors).</param>
/// <param name="MaxMonthlyAppointments">Appointments that may be booked per calendar month.</param>
public sealed record PlanLimits(int? MaxDoctors, int? MaxStaff, int? MaxMonthlyAppointments)
{
    public static PlanLimits DefaultsFor(HospitalPlan plan) => plan switch
    {
        HospitalPlan.Basic => new PlanLimits(MaxDoctors: 10, MaxStaff: 25, MaxMonthlyAppointments: 3_000),
        HospitalPlan.Standard => new PlanLimits(MaxDoctors: 50, MaxStaff: 120, MaxMonthlyAppointments: 20_000),
        HospitalPlan.Premium => new PlanLimits(MaxDoctors: null, MaxStaff: null, MaxMonthlyAppointments: null),
        _ => throw new ArgumentOutOfRangeException(nameof(plan), plan, "Unknown plan."),
    };

    /// <summary>Throws if any limit is zero or negative.</summary>
    public PlanLimits Validated()
    {
        var errors = new Dictionary<string, string[]>();
        if (MaxDoctors is <= 0) errors["maxDoctors"] = ["Must be at least 1, or empty for no limit."];
        if (MaxStaff is <= 0) errors["maxStaff"] = ["Must be at least 1, or empty for no limit."];
        if (MaxMonthlyAppointments is <= 0) errors["maxMonthlyAppointments"] = ["Must be at least 1, or empty for no limit."];
        if (MaxDoctors is not null && MaxStaff is not null && MaxDoctors > MaxStaff)
            errors["maxDoctors"] = ["Cannot be more than the staff limit, because every doctor is a staff account."];
        return errors.Count == 0 ? this : throw new Common.ValidationException(errors);
    }
}
