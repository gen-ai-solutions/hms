using Hms.Domain.Common;
using Hms.Domain.Patients;
using Hms.Domain.Visits;

namespace Hms.UnitTests.Domain;

public sealed class VisitTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 4, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2027, 1, 4);

    private static Visit Draft() => Visit.Start(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Now);

    private static void Write(Visit v, Vitals? vitals = null, string? complaint = "Cough for a week", IReadOnlyList<Diagnosis>? diagnoses = null,
        DateOnly? followUp = null, string? followUpNote = null) =>
        v.Write(vitals, complaint, "Chest clear.", diagnoses ?? [], [], "Rest and fluids.", followUp, followUpNote, Day, Now);

    [Fact]
    public void Vitals_outside_human_ranges_are_refused_as_typing_mistakes()
    {
        new Vitals(TemperatureC: 37.2m, PulsePerMinute: 80, SystolicMmHg: 120, DiastolicMmHg: 80, OxygenSaturationPercent: 98).Validate();
        Assert.Contains("vitals.TemperatureC", Assert.Throws<ValidationException>(() => new Vitals(TemperatureC: 372m).Validate()).Errors.Keys);
        Assert.Contains("vitals.diastolicMmHg", Assert.Throws<ValidationException>(() => new Vitals(SystolicMmHg: 120).Validate()).Errors.Keys);
        Assert.Contains("vitals.diastolicMmHg", Assert.Throws<ValidationException>(() => new Vitals(SystolicMmHg: 80, DiastolicMmHg: 120).Validate()).Errors.Keys);
        Assert.Equal(24.2m, new Vitals(WeightKg: 70m, HeightCm: 170m).BodyMassIndex);
        Assert.Null(new Vitals(WeightKg: 70m).BodyMassIndex);
    }

    [Theory]
    [InlineData("j06.9", "J06.9")]
    [InlineData("E11", "E11")]
    [InlineData(" I10 ", "I10")]
    public void Diagnosis_codes_follow_ICD_10(string code, string expected) =>
        Assert.Equal(expected, Diagnosis.Create("Something", code, 0).Code);

    [Theory]
    [InlineData("J6")]
    [InlineData("1234")]
    [InlineData("J06.")]
    public void Wrong_diagnosis_codes_are_refused(string code) =>
        Assert.Throws<ValidationException>(() => Diagnosis.Create("Something", code, 0));

    [Fact]
    public void Prescription_lines_need_medicine_dose_and_frequency_and_sane_durations()
    {
        var line = PrescriptionLine.Create(" Amoxicillin 500 mg ", "1 capsule", "three times a day", 5, null, null, 0);
        Assert.Equal("Amoxicillin 500 mg", line.Medicine);
        var errors = Assert.Throws<ValidationException>(() => PrescriptionLine.Create("", " ", null, 0, null, null, 2)).Errors;
        Assert.Contains("prescription[2].medicine", errors.Keys);
        Assert.Contains("prescription[2].dose", errors.Keys);
        Assert.Contains("prescription[2].frequency", errors.Keys);
        Assert.Contains("prescription[2].durationDays", errors.Keys);
    }

    [Fact]
    public void A_draft_is_written_then_signed_and_changes_only_by_addendum_after()
    {
        var v = Draft();
        Write(v, vitals: new Vitals(), diagnoses: [Diagnosis.Create("Acute bronchitis", "J20.9", 0)]);
        Assert.Null(v.Vitals); // empty vitals are not kept
        Assert.Equal(VisitStatus.Draft, v.Status);
        v.Sign(Guid.CreateVersion7(), Now);
        Assert.Equal(VisitStatus.Final, v.Status);
        Assert.Equal("visit_signed", Assert.Throws<BusinessRuleException>(() => Write(v)).Code);
        Assert.Equal("visit_signed", Assert.Throws<BusinessRuleException>(() => v.Sign(Guid.CreateVersion7(), Now)).Code);
        v.AddAddendum(Guid.CreateVersion7(), "Dr Raza", "X-ray normal.", Now.AddDays(1));
        Assert.Equal("X-ray normal.", Assert.Single(v.Addenda).Text);
        Assert.Throws<ValidationException>(() => v.AddAddendum(Guid.CreateVersion7(), "Dr Raza", " ", Now));
        Assert.Equal("visit_not_signed", Assert.Throws<BusinessRuleException>(() => Draft().AddAddendum(Guid.CreateVersion7(), "Dr", "x", Now)).Code);
    }

    [Fact]
    public void An_empty_visit_cannot_be_signed()
    {
        var v = Draft();
        Write(v, complaint: null);
        Assert.Equal("visit_incomplete", Assert.Throws<BusinessRuleException>(() => v.Sign(Guid.CreateVersion7(), Now)).Code);
    }

    [Fact]
    public void Follow_ups_are_after_the_visit_within_a_year_and_a_note_needs_a_date()
    {
        Write(Draft(), followUp: Day.AddDays(14), followUpNote: "Recheck chest");
        Assert.Contains("followUpDate", Assert.Throws<ValidationException>(() => Write(Draft(), followUp: Day)).Errors.Keys);
        Assert.Contains("followUpDate", Assert.Throws<ValidationException>(() => Write(Draft(), followUp: Day.AddDays(400))).Errors.Keys);
        Assert.Contains("followUpDate", Assert.Throws<ValidationException>(() => Write(Draft(), followUpNote: "Recheck")).Errors.Keys);
    }

    [Fact]
    public void Medicine_allergies_are_matched_by_drug_class_and_brand()
    {
        var allergies = new[]
        {
            new PatientAllergy("penicillins", AllergySeverity.Severe, null),
            new PatientAllergy("nsaids", AllergySeverity.Mild, null),
            new PatientAllergy("peanut", AllergySeverity.Severe, null),
        };
        var prescription = new[]
        {
            PrescriptionLine.Create("Augmentin 625 mg", "1 tablet", "twice a day", 5, null, null, 0),
            PrescriptionLine.Create("Paracetamol 500 mg", "2 tablets", "as needed", null, null, null, 1),
            PrescriptionLine.Create("Brufen 400 mg", "1 tablet", "three times a day", 3, null, null, 2),
        };
        var matches = MedicineAllergyCheck.Find(prescription, allergies);
        Assert.Equal([(0, "penicillins"), (2, "nsaids")], matches.Select(m => (m.Line, m.AllergenCode)));
        Assert.Empty(MedicineAllergyCheck.Find(prescription, [new PatientAllergy("milk", AllergySeverity.Mild, null)]));
    }
}
