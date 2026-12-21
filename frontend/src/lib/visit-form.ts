import type { Diagnosis, PrescriptionLine, Visit, Vitals } from "@/lib/api/types";

/** The visit draft as the editor holds it: every field as typed text. */
export type VisitDraft = {
  vitals: Record<keyof Vitals, string>;
  chiefComplaint: string;
  clinicalNotes: string;
  diagnoses: { description: string; code: string }[];
  prescription: { medicine: string; dose: string; frequency: string; durationDays: string; instructions: string; allergyOverrideReason: string }[];
  adviceToPatient: string;
  followUpDate: string;
  followUpNote: string;
};

export const vitalFields = [
  "temperatureC",
  "pulsePerMinute",
  "systolicMmHg",
  "diastolicMmHg",
  "respiratoryRatePerMinute",
  "oxygenSaturationPercent",
  "weightKg",
  "heightCm",
] as const satisfies readonly (keyof Vitals)[];

const str = (v: unknown) => (v === null || v === undefined ? "" : String(v));

/** A saved visit (or nothing) as an editable draft. */
export function draftFrom(visit: Visit | null): VisitDraft {
  const vitals = Object.fromEntries(vitalFields.map((f) => [f, str(visit?.vitals?.[f])])) as Record<keyof Vitals, string>;
  return {
    vitals,
    chiefComplaint: visit?.chiefComplaint ?? "",
    clinicalNotes: visit?.clinicalNotes ?? "",
    diagnoses: (visit?.diagnoses ?? []).map((d) => ({ description: d.description, code: d.code ?? "" })),
    prescription: (visit?.prescription ?? []).map((p) => ({
      medicine: p.medicine,
      dose: p.dose,
      frequency: p.frequency,
      durationDays: str(p.durationDays),
      instructions: p.instructions ?? "",
      allergyOverrideReason: p.allergyOverrideReason ?? "",
    })),
    adviceToPatient: visit?.adviceToPatient ?? "",
    followUpDate: visit?.followUpDate ?? "",
    followUpNote: visit?.followUpNote ?? "",
  };
}

const text = (v: unknown) => (typeof v === "string" && v.trim() !== "" ? v.trim() : null);

/** A number from a typed field, or null. "37,5" (comma decimal) is read as 37.5; anything else non-numeric is null. */
export function numberOrNull(v: unknown): number | null {
  const t = text(v);
  if (t === null) return null;
  const n = Number(t.replace(",", "."));
  return Number.isFinite(n) ? n : null;
}

/**
 * Turns the editor's JSON into the API's request. Tolerant on purpose: rows with nothing
 * typed are dropped, blank fields become null, and the API does the real checks.
 */
export function visitRequestFromJson(json: string | null): Record<string, unknown> {
  let raw: Partial<VisitDraft> = {};
  try {
    raw = json ? (JSON.parse(json) as Partial<VisitDraft>) : {};
  } catch {
    raw = {};
  }
  const vitalsIn = (raw.vitals ?? {}) as Partial<Record<keyof Vitals, unknown>>;
  const vitals = Object.fromEntries(vitalFields.map((f) => [f, numberOrNull(vitalsIn[f])]));
  const diagnoses: Diagnosis[] = (Array.isArray(raw.diagnoses) ? raw.diagnoses : [])
    .map((d) => ({ description: text(d?.description) ?? "", code: text(d?.code) }))
    .filter((d) => d.description !== "" || d.code !== null);
  const prescription: PrescriptionLine[] = (Array.isArray(raw.prescription) ? raw.prescription : [])
    .map((p) => ({
      medicine: text(p?.medicine) ?? "",
      dose: text(p?.dose) ?? "",
      frequency: text(p?.frequency) ?? "",
      durationDays: numberOrNull(p?.durationDays),
      instructions: text(p?.instructions),
      allergyOverrideReason: text(p?.allergyOverrideReason),
    }))
    .filter((p) => p.medicine !== "" || p.dose !== "" || p.frequency !== "");
  return {
    vitals: Object.values(vitals).every((v) => v === null) ? null : vitals,
    chiefComplaint: text(raw.chiefComplaint),
    clinicalNotes: text(raw.clinicalNotes),
    diagnoses,
    prescription,
    adviceToPatient: text(raw.adviceToPatient),
    followUpDate: text(raw.followUpDate),
    followUpNote: text(raw.followUpNote),
  };
}
