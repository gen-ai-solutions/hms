using System.Collections.Frozen;

namespace Hms.Domain.Patients;

/// <summary>One known allergen: a stable code, a name to show and a category.</summary>
public sealed record Allergen(string Code, string Name, AllergenCategory Category);

public enum AllergenCategory
{
    Medicine,
    Food,
    Environmental,
    Other,
}

/// <summary>
/// The coded list patients and staff choose allergies from. The plan requires
/// allergies as coded items, not free text, so the medication safety check (after
/// Stage 6) can match them against prescriptions reliably. Medicine codes are
/// drug classes, because an allergy to one penicillin applies to the class.
/// Anything not listed uses <c>other</c> with a description.
/// </summary>
public static class AllergenCatalog
{
    public const string OtherCode = "other";

    public static readonly IReadOnlyList<Allergen> All =
    [
        new("penicillins", "Penicillins (e.g. amoxicillin)", AllergenCategory.Medicine),
        new("cephalosporins", "Cephalosporins (e.g. ceftriaxone)", AllergenCategory.Medicine),
        new("sulfonamides", "Sulfonamide (sulfa) antibiotics", AllergenCategory.Medicine),
        new("macrolides", "Macrolides (e.g. azithromycin)", AllergenCategory.Medicine),
        new("fluoroquinolones", "Fluoroquinolones (e.g. ciprofloxacin)", AllergenCategory.Medicine),
        new("nsaids", "NSAIDs (e.g. ibuprofen, diclofenac)", AllergenCategory.Medicine),
        new("aspirin", "Aspirin", AllergenCategory.Medicine),
        new("paracetamol", "Paracetamol", AllergenCategory.Medicine),
        new("opioids", "Opioids (e.g. codeine, tramadol)", AllergenCategory.Medicine),
        new("local-anaesthetics", "Local anaesthetics (e.g. lidocaine)", AllergenCategory.Medicine),
        new("iodinated-contrast", "Iodinated contrast dye", AllergenCategory.Medicine),
        new("anticonvulsants", "Anticonvulsants (e.g. carbamazepine)", AllergenCategory.Medicine),
        new("insulin", "Insulin (animal or analogue)", AllergenCategory.Medicine),
        new("latex", "Latex", AllergenCategory.Environmental),
        new("peanut", "Peanut", AllergenCategory.Food),
        new("tree-nuts", "Tree nuts", AllergenCategory.Food),
        new("egg", "Egg", AllergenCategory.Food),
        new("milk", "Cow's milk", AllergenCategory.Food),
        new("wheat", "Wheat / gluten", AllergenCategory.Food),
        new("soy", "Soy", AllergenCategory.Food),
        new("fish", "Fish", AllergenCategory.Food),
        new("shellfish", "Shellfish", AllergenCategory.Food),
        new("sesame", "Sesame", AllergenCategory.Food),
        new("insect-stings", "Bee or wasp stings", AllergenCategory.Environmental),
        new("dust-mite", "House dust mite", AllergenCategory.Environmental),
        new("pollen", "Pollen", AllergenCategory.Environmental),
        new(OtherCode, "Other (describe)", AllergenCategory.Other),
    ];

    private static readonly FrozenDictionary<string, Allergen> ByCode = All.ToFrozenDictionary(a => a.Code, StringComparer.Ordinal);

    public static Allergen? Find(string? code) =>
        code is not null && ByCode.TryGetValue(code.Trim().ToLowerInvariant(), out var allergen) ? allergen : null;
}
