using Hms.Domain.Hospitals;

namespace Hms.Application.Platform;

public sealed record HospitalSummary(
    Guid Id, string Name, string Slug, HospitalStatus Status, HospitalPlan Plan, string? City, DateTimeOffset CreatedAt);

public sealed record HospitalDetails(
    Guid Id,
    string Name,
    string Slug,
    HospitalStatus Status,
    HospitalPlan Plan,
    PlanLimits Limits,
    string TimeZoneId,
    string? ContactPhone,
    string? ContactEmail,
    string? Address,
    string? City,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? PausedAt,
    DateTimeOffset? RemovedAt);

public sealed record CreateHospitalRequest(
    string Name,
    string Slug,
    HospitalPlan Plan = HospitalPlan.Basic,
    string? TimeZoneId = null,
    string? ContactPhone = null,
    string? ContactEmail = null,
    string? Address = null,
    string? City = null);

public sealed record UpdateHospitalRequest(
    string Name,
    string? TimeZoneId,
    string? ContactPhone,
    string? ContactEmail,
    string? Address,
    string? City);

/// <summary>Leave <see cref="Limits"/> empty to use the plan's defaults.</summary>
public sealed record ChangePlanRequest(HospitalPlan Plan, PlanLimits? Limits);

internal static class HospitalMapping
{
    public static HospitalDetails ToDetails(this Hospital h) => new(
        h.Id, h.Name, h.Slug, h.Status, h.Plan, h.Limits, h.TimeZoneId, h.ContactPhone, h.ContactEmail,
        h.Address, h.City, h.CreatedAt, h.UpdatedAt, h.PausedAt, h.RemovedAt);
}
