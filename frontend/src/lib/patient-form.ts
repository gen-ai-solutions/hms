import { bool, text } from "@/lib/forms";

/** Reads the allergy checkboxes: `allergy:<code>` ticked, with `severity:<code>` beside it, plus free-text others. */
export function readAllergies(form: FormData) {
  const allergies: { code: string; severity: string; description?: string | null }[] = [];
  for (const [key, value] of form.entries()) {
    if (!key.startsWith("allergy:") || value !== "on") continue;
    const code = key.slice("allergy:".length);
    allergies.push({ code, severity: text(form, `severity:${code}`) ?? "Unknown" });
  }
  for (const description of (text(form, "otherAllergy") ?? "").split(/[,\n]/).map((s) => s.trim()).filter(Boolean)) {
    allergies.push({ code: "other", severity: "Unknown", description });
  }
  return allergies;
}

/** The full patient-profile request body, from the patient details form. */
export function patientProfileBody(form: FormData) {
  const contactName = text(form, "contactName");
  const contactPhone = text(form, "contactPhone");
  return {
    fullName: text(form, "fullName") ?? "",
    phone: text(form, "phone") ?? "",
    email: text(form, "email"),
    dateOfBirth: text(form, "dateOfBirth"),
    sex: text(form, "sex"),
    bloodGroup: text(form, "bloodGroup"),
    allergies: readAllergies(form),
    noKnownAllergies: bool(form, "noKnownAllergies"),
    emergencyContact:
      contactName || contactPhone
        ? { name: contactName ?? "", relationship: text(form, "contactRelationship") ?? "", phone: contactPhone ?? "" }
        : null,
    nationalId: bool(form, "removeNationalId") ? "" : text(form, "nationalId"),
    receiveReminders: bool(form, "receiveReminders"),
  };
}
