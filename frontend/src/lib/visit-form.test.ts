import { describe, expect, it } from "vitest";
import { draftFrom, numberOrNull, visitRequestFromJson } from "./visit-form";

describe("visit form", () => {
  it("reads numbers as typed, including a comma decimal", () => {
    expect(numberOrNull("37,5")).toBe(37.5);
    expect(numberOrNull(" 120 ")).toBe(120);
    expect(numberOrNull("")).toBeNull();
    expect(numberOrNull("high")).toBeNull();
  });

  it("drops empty rows and blank fields, and sends no vitals when none were typed", () => {
    const draft = draftFrom(null);
    draft.diagnoses = [{ description: " Fever ", code: "r50.9" }, { description: "", code: "" }];
    draft.prescription = [
      { medicine: "Paracetamol 500 mg", dose: "2 tablets", frequency: "as needed", durationDays: "", instructions: "", allergyOverrideReason: "" },
      { medicine: "", dose: "", frequency: "", durationDays: "3", instructions: "", allergyOverrideReason: "" },
    ];
    const request = visitRequestFromJson(JSON.stringify(draft));
    expect(request.vitals).toBeNull();
    expect(request.diagnoses).toEqual([{ description: "Fever", code: "r50.9" }]);
    expect(request.prescription).toEqual([
      { medicine: "Paracetamol 500 mg", dose: "2 tablets", frequency: "as needed", durationDays: null, instructions: null, allergyOverrideReason: null },
    ]);
    expect(request.chiefComplaint).toBeNull();
  });

  it("keeps a partly filled line so the API can say what is missing", () => {
    const draft = draftFrom(null);
    draft.prescription = [{ medicine: "Amoxicillin", dose: "", frequency: "", durationDays: "", instructions: "", allergyOverrideReason: "" }];
    expect(visitRequestFromJson(JSON.stringify(draft)).prescription).toHaveLength(1);
  });

  it("survives broken input", () => {
    expect(visitRequestFromJson("{not json").diagnoses).toEqual([]);
    expect(visitRequestFromJson(null).vitals).toBeNull();
  });

  it("round-trips a saved visit", () => {
    const draft = draftFrom({
      id: "v", appointmentId: "a", date: "2027-01-04", doctorName: "Dr", departmentName: "Medicine", status: "Draft",
      vitals: { temperatureC: 38.4, pulsePerMinute: 96 }, bodyMassIndex: null, chiefComplaint: "Cough", clinicalNotes: "Notes",
      diagnoses: [{ description: "Bronchitis", code: "J20.9" }],
      prescription: [{ medicine: "Azithromycin 500 mg", dose: "1 tablet", frequency: "once a day", durationDays: 3, instructions: null }],
      adviceToPatient: null, followUpDate: "2027-01-11", followUpNote: null, addenda: [], updatedAt: "", signedAt: null,
    });
    const request = visitRequestFromJson(JSON.stringify(draft));
    expect(request.vitals).toMatchObject({ temperatureC: 38.4, pulsePerMinute: 96, weightKg: null });
    expect(request.followUpDate).toBe("2027-01-11");
  });
});
