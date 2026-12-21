using Hms.Domain.Common;

namespace Hms.Domain.Patients;

/// <summary>One recorded allergy. <see cref="Description"/> is required for <c>other</c>.</summary>
public sealed record PatientAllergy(string Code, AllergySeverity Severity, string? Description)
{
    public static PatientAllergy Create(string? code, AllergySeverity severity, string? description, int index)
    {
        var field = $"allergies[{index}]";
        var allergen = AllergenCatalog.Find(code)
            ?? throw new ValidationException(field, "Choose an allergy from the list, or 'Other' and describe it.");
        var text = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (allergen.Code == AllergenCatalog.OtherCode && text is null)
        {
            throw new ValidationException(field, "Describe the allergy.");
        }

        if (text is { Length: > 200 })
        {
            throw new ValidationException(field, "Use at most 200 characters.");
        }

        return new PatientAllergy(allergen.Code, severity, text);
    }
}

/// <summary>Who to call in an emergency.</summary>
public sealed record EmergencyContact(string Name, string Relationship, string Phone)
{
    public static EmergencyContact? Create(string? name, string? relationship, string? phone)
    {
        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length is < 2 or > 120)
        {
            throw new ValidationException("emergencyContact.name", "Enter the contact's name.");
        }

        var relation = relationship?.Trim() ?? string.Empty;
        if (relation.Length is < 2 or > 40)
        {
            throw new ValidationException("emergencyContact.relationship", "Say how they are related, for example Mother.");
        }

        return new EmergencyContact(trimmedName, relation, PhoneNumber.Parse(phone, "emergencyContact.phone").Value);
    }
}
