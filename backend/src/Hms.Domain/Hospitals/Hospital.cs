using Hms.Domain.Common;

namespace Hms.Domain.Hospitals;

/// <summary>
/// One customer hospital on the platform (a tenant). This is the only table that does
/// not belong to a hospital; everything else carries a hospital id.
/// </summary>
public sealed class Hospital : Entity
{
    public const string DefaultTimeZone = "Asia/Karachi";

    // For EF Core.
    private Hospital() { }

    private Hospital(string name, string slug, HospitalPlan plan, PlanLimits limits, string timeZoneId, DateTimeOffset now)
    {
        Name = name;
        Slug = slug;
        Plan = plan;
        Limits = limits;
        TimeZoneId = timeZoneId;
        Status = HospitalStatus.Active;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Unique address name; see <see cref="HospitalSlug"/>. Never changes once created.</summary>
    public string Slug { get; private set; } = string.Empty;

    public HospitalStatus Status { get; private set; }
    public HospitalPlan Plan { get; private set; }
    public PlanLimits Limits { get; private set; } = PlanLimits.DefaultsFor(HospitalPlan.Basic);

    /// <summary>IANA time zone the hospital works in. Slots and reports use it.</summary>
    public string TimeZoneId { get; private set; } = DefaultTimeZone;

    public string? ContactPhone { get; private set; }
    public string? ContactEmail { get; private set; }
    public string? Address { get; private set; }
    public string? City { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? PausedAt { get; private set; }
    public DateTimeOffset? RemovedAt { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin); stops two edits silently overwriting each other.</summary>
    public uint Version { get; private set; }

    public static Hospital Create(
        string name,
        string slug,
        HospitalPlan plan,
        PlanLimits? limits,
        string? timeZoneId,
        DateTimeOffset now)
    {
        var hospital = new Hospital(
            ValidName(name),
            HospitalSlug.Validate(slug),
            plan,
            (limits ?? PlanLimits.DefaultsFor(plan)).Validated(),
            ValidTimeZone(timeZoneId),
            now);
        return hospital;
    }

    public void UpdateDetails(string name, string? timeZoneId, string? contactPhone, string? contactEmail,
        string? address, string? city, DateTimeOffset now)
    {
        EnsureNotRemoved();
        Name = ValidName(name);
        TimeZoneId = ValidTimeZone(timeZoneId);
        ContactPhone = string.IsNullOrWhiteSpace(contactPhone) ? null : PhoneNumber.Parse(contactPhone, "contactPhone").Value;
        ContactEmail = ValidEmail(contactEmail);
        Address = Trimmed(address, 300, "address");
        City = Trimmed(city, 100, "city");
        UpdatedAt = now;
    }

    public void ChangePlan(HospitalPlan plan, PlanLimits? limits, DateTimeOffset now)
    {
        EnsureNotRemoved();
        Plan = plan;
        Limits = (limits ?? PlanLimits.DefaultsFor(plan)).Validated();
        UpdatedAt = now;
    }

    public void Pause(DateTimeOffset now)
    {
        if (Status != HospitalStatus.Active)
        {
            throw new BusinessRuleException("hospital_not_active", "Only an active hospital can be paused.");
        }

        Status = HospitalStatus.Paused;
        PausedAt = now;
        UpdatedAt = now;
    }

    public void Resume(DateTimeOffset now)
    {
        if (Status != HospitalStatus.Paused)
        {
            throw new BusinessRuleException("hospital_not_paused", "Only a paused hospital can be resumed.");
        }

        Status = HospitalStatus.Active;
        PausedAt = null;
        UpdatedAt = now;
    }

    /// <summary>Takes the hospital off the platform. Cannot be undone from the app; data is kept.</summary>
    public void Remove(DateTimeOffset now)
    {
        EnsureNotRemoved();
        Status = HospitalStatus.Removed;
        RemovedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Converts a UTC instant to the hospital's local time.</summary>
    public DateTimeOffset ToLocal(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId));

    private void EnsureNotRemoved()
    {
        if (Status == HospitalStatus.Removed)
        {
            throw new BusinessRuleException("hospital_removed", "This hospital has been removed and cannot be changed.");
        }
    }

    private static string ValidName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length is >= 2 and <= 120
            ? trimmed
            : throw new ValidationException("name", "Enter a name between 2 and 120 characters.");
    }

    private static string ValidTimeZone(string? timeZoneId)
    {
        var id = string.IsNullOrWhiteSpace(timeZoneId) ? DefaultTimeZone : timeZoneId.Trim();
        return TimeZoneInfo.TryFindSystemTimeZoneById(id, out _)
            ? id
            : throw new ValidationException("timeZoneId", "Unknown time zone. Use an IANA name such as Asia/Karachi.");
    }

    private static string? ValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var trimmed = email.Trim();
        var at = trimmed.IndexOf('@', StringComparison.Ordinal);
        return trimmed.Length <= 254 && at > 0 && at < trimmed.Length - 3 && trimmed.IndexOf('.', at) > at + 1
            ? trimmed
            : throw new ValidationException("contactEmail", "Enter a valid email address.");
    }

    private static string? Trimmed(string? value, int max, string field)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : throw new ValidationException(field, $"Use at most {max} characters.");
    }
}
