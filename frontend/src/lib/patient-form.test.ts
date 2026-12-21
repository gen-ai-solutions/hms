import { describe, expect, it } from "vitest";
import { patientProfileBody, readAllergies } from "./patient-form";

function form(entries: [string, string][]) {
  const f = new FormData();
  for (const [k, v] of entries) f.append(k, v);
  return f;
}

describe("patient form", () => {
  it("reads ticked allergies with their severity and splits other allergies", () => {
    const f = form([
      ["allergy:penicillins", "on"],
      ["severity:penicillins", "Severe"],
      ["severity:aspirin", "Mild"],
      ["otherAllergy", "Mango, chalk dust\nlatex gloves"],
    ]);
    expect(readAllergies(f)).toEqual([
      { code: "penicillins", severity: "Severe" },
      { code: "other", severity: "Unknown", description: "Mango" },
      { code: "other", severity: "Unknown", description: "chalk dust" },
      { code: "other", severity: "Unknown", description: "latex gloves" },
    ]);
  });

  it("keeps the CNIC unless asked to remove it, and drops an empty emergency contact", () => {
    expect(patientProfileBody(form([["fullName", "Ali"]])).nationalId).toBeNull();
    expect(patientProfileBody(form([["removeNationalId", "on"], ["nationalId", "42101-1234567-1"]])).nationalId).toBe("");
    expect(patientProfileBody(form([])).emergencyContact).toBeNull();
  });
});
