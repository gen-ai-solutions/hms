using Hms.Domain.Common;

namespace Hms.Domain.Hospitals;

/// <summary>
/// A clinical department inside one hospital (Cardiology, Paediatrics, ...).
/// Stage 1 introduces the table as the first hospital-owned data; Stage 3 adds
/// opening hours, managers and the management screens.
/// </summary>
public sealed class Department : Entity, IHospitalOwned, IAuditable
{
    private Department() { }

    public Department(string name, string? description)
    {
        Rename(name, description);
        IsActive = true;
    }

    public Guid HospitalId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }

    private List<Scheduling.TimeRange>? _openingHours;

    /// <summary>The department's own hours, or null to use the hospital's.</summary>
    public IReadOnlyList<Scheduling.TimeRange>? OpeningHours => _openingHours;

    public uint Version { get; private set; }

    /// <summary>Null or an empty list means "same as the hospital".</summary>
    public void SetOpeningHours(IEnumerable<Scheduling.TimeRange>? hours)
    {
        var validated = Scheduling.WeeklyHours.Validate(hours, "openingHours");
        _openingHours = validated.Count == 0 ? null : [.. validated];
    }

    public void Rename(string name, string? description)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is < 2 or > 100)
        {
            throw new ValidationException("name", "Enter a name between 2 and 100 characters.");
        }

        var desc = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (desc is { Length: > 500 })
        {
            throw new ValidationException("description", "Use at most 500 characters.");
        }

        Name = trimmed;
        Description = desc;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
