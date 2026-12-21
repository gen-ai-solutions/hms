using Hms.Domain.Patients;

namespace Hms.Domain.Visits;

/// <summary>A prescribed medicine that matches one of the patient's recorded medicine allergies.</summary>
public sealed record AllergyMatch(int Line, string Medicine, string AllergenCode, string AllergenName);

/// <summary>
/// Warns when a prescribed medicine's name matches a recorded medicine allergy, by drug
/// class (an allergy to penicillins covers amoxicillin). It is a name check on common
/// generic and Pakistani brand names, not a full drug database: it catches the common
/// mistakes and says so, and the doctor stays responsible for the prescription.
/// </summary>
public static class MedicineAllergyCheck
{
    private static readonly Dictionary<string, string[]> NamesByAllergen = new(StringComparer.Ordinal)
    {
        ["penicillins"] = ["penicillin", "amoxicillin", "amoxycillin", "ampicillin", "cloxacillin", "flucloxacillin", "co-amoxiclav", "augmentin", "piperacillin", "benzathine"],
        ["cephalosporins"] = ["cef", "ceph", "velosef", "rocephin"],
        ["sulfonamides"] = ["sulfa", "sulpha", "sulfamethoxazole", "co-trimoxazole", "cotrimoxazole", "septran", "bactrim"],
        ["macrolides"] = ["azithromycin", "clarithromycin", "erythromycin", "klaricid", "azomax"],
        ["fluoroquinolones"] = ["floxacin", "ciproxin", "levoxin"],
        ["nsaids"] = ["ibuprofen", "brufen", "diclofenac", "voltral", "naproxen", "mefenamic", "ponstan", "ketorolac", "piroxicam", "celecoxib", "etoricoxib", "aspirin", "disprin"],
        ["aspirin"] = ["aspirin", "acetylsalicylic", "disprin", "ascard", "loprin"],
        ["paracetamol"] = ["paracetamol", "acetaminophen", "panadol", "calpol", "tylenol"],
        ["opioids"] = ["codeine", "tramadol", "tramal", "morphine", "tapentadol", "oxycodone", "fentanyl", "pethidine", "nalbuphine"],
        ["local-anaesthetics"] = ["lidocaine", "lignocaine", "xylocaine", "bupivacaine", "prilocaine"],
        ["iodinated-contrast"] = ["iohexol", "iopamidol", "iodixanol", "omnipaque", "contrast"],
        ["anticonvulsants"] = ["carbamazepine", "tegral", "phenytoin", "epival", "lamotrigine", "oxcarbazepine", "valproate"],
        ["insulin"] = ["insulin", "mixtard", "lantus", "humulin", "novorapid"],
    };

    public static IReadOnlyList<AllergyMatch> Find(IEnumerable<PrescriptionLine> prescription, IEnumerable<PatientAllergy> allergies)
    {
        ArgumentNullException.ThrowIfNull(prescription);
        ArgumentNullException.ThrowIfNull(allergies);
        var codes = allergies.Select(a => a.Code).Where(NamesByAllergen.ContainsKey).Distinct().ToList();
        var matches = new List<AllergyMatch>();
        var index = 0;
        foreach (var line in prescription)
        {
            var name = line.Medicine.ToLowerInvariant();
            foreach (var code in codes.Where(c => NamesByAllergen[c].Any(name.Contains)))
            {
                matches.Add(new AllergyMatch(index, line.Medicine, code, AllergenCatalog.Find(code)?.Name ?? code));
            }

            index++;
        }

        return matches;
    }
}
