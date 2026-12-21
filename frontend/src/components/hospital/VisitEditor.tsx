"use client";

import { useActionState, useState, type ReactNode } from "react";
import { Button, Field, TextAreaField } from "@/components/ui";
import { FormMessage, SubmitButton } from "@/components/ui/forms";
import type { Messages } from "@/i18n";
import { initialFormState, type FormState } from "@/lib/api/problem";
import type { Visit } from "@/lib/api/types";
import { draftFrom, vitalFields, type VisitDraft } from "@/lib/visit-form";

type T = Pick<Messages, "visits" | "common">;
type Action = (state: FormState, form: FormData) => Promise<FormState>;

const emptyDiagnosis = { description: "", code: "" };
const emptyLine = { medicine: "", dose: "", frequency: "", durationDays: "", instructions: "", allergyOverrideReason: "" };

function Errors({ errors }: { errors?: string[] }) {
  if (!errors?.length) return null;
  return <p className="text-xs text-red-700 dark:text-red-400" role="alert">{errors.join(" ")}</p>;
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <fieldset className="flex flex-col gap-3 rounded-lg border border-zinc-200 p-4 dark:border-zinc-800">
      <legend className="px-1 text-sm font-semibold">{title}</legend>
      {children}
    </fieldset>
  );
}

/**
 * The doctor's visit form. The whole draft travels to the server action as JSON in one
 * hidden field, so diagnoses and medicines can be added and removed freely; the API checks
 * every field and its errors come back keyed by field (for example `prescription[1].dose`).
 */
export function VisitEditor({ action, initial, t }: { action: Action; initial: Visit | null; t: T }) {
  const [state, formAction] = useActionState(action, initialFormState);
  const [draft, setDraft] = useState<VisitDraft>(() => {
    const d = draftFrom(initial);
    return { ...d, diagnoses: d.diagnoses.length ? d.diagnoses : [emptyDiagnosis], prescription: d.prescription };
  });
  const errors = state.ok ? {} : (state.fieldErrors ?? {});
  const set = (patch: Partial<VisitDraft>) => setDraft((d) => ({ ...d, ...patch }));
  const setDiagnosis = (i: number, patch: Partial<VisitDraft["diagnoses"][number]>) =>
    set({ diagnoses: draft.diagnoses.map((d, j) => (j === i ? { ...d, ...patch } : d)) });
  const setLine = (i: number, patch: Partial<VisitDraft["prescription"][number]>) =>
    set({ prescription: draft.prescription.map((p, j) => (j === i ? { ...p, ...patch } : p)) });

  return (
    <form action={formAction} className="flex flex-col gap-4" noValidate>
      <input type="hidden" name="visit" value={JSON.stringify(draft)} />
      <FormMessage state={state} success={state.data?.signed ? t.visits.signed : t.visits.saved} />

      <Section title={t.visits.vitals}>
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          {vitalFields.map((f) => (
            <div key={f}>
              <Field label={t.visits[f]} name={`v-${f}`} inputMode="decimal" value={draft.vitals[f]}
                onChange={(e) => set({ vitals: { ...draft.vitals, [f]: e.target.value } })} />
              <Errors errors={errors[`vitals.${f}`]} />
            </div>
          ))}
        </div>
      </Section>

      <TextAreaField label={t.visits.chiefComplaint} name="v-complaint" rows={2} value={draft.chiefComplaint}
        onChange={(e) => set({ chiefComplaint: e.target.value })} errors={errors.chiefComplaint} />
      <TextAreaField label={t.visits.clinicalNotes} name="v-notes" rows={6} hint={t.visits.clinicalNotesHint} value={draft.clinicalNotes}
        onChange={(e) => set({ clinicalNotes: e.target.value })} errors={errors.clinicalNotes} />

      <Section title={t.visits.diagnoses}>
        {draft.diagnoses.map((d, i) => (
          <div key={i} className="grid gap-2 sm:grid-cols-[1fr_10rem_auto] sm:items-end" data-testid="diagnosis-row">
            <div>
              <Field label={t.visits.diagnosis} name={`d-${i}`} value={d.description} onChange={(e) => setDiagnosis(i, { description: e.target.value })} />
              <Errors errors={errors[`diagnoses[${i}].description`]} />
            </div>
            <div>
              <Field label={t.visits.icd10} name={`dc-${i}`} value={d.code} onChange={(e) => setDiagnosis(i, { code: e.target.value })} />
              <Errors errors={errors[`diagnoses[${i}].code`]} />
            </div>
            <Button type="button" variant="ghost" onClick={() => set({ diagnoses: draft.diagnoses.filter((_, j) => j !== i) })}>{t.visits.remove}</Button>
          </div>
        ))}
        <Errors errors={errors.diagnoses} />
        <div><Button type="button" variant="secondary" onClick={() => set({ diagnoses: [...draft.diagnoses, emptyDiagnosis] })}>{t.visits.addDiagnosis}</Button></div>
      </Section>

      <Section title={t.visits.prescription}>
        {draft.prescription.map((p, i) => {
          const allergy = errors[`prescription[${i}].allergyOverrideReason`];
          return (
            <div key={i} className="flex flex-col gap-2 border-b border-zinc-100 pb-3 dark:border-zinc-900" data-testid="prescription-row">
              <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-[2fr_1fr_1fr_6rem]">
                <div>
                  <Field label={t.visits.medicine} name={`m-${i}`} value={p.medicine} onChange={(e) => setLine(i, { medicine: e.target.value })} />
                  <Errors errors={errors[`prescription[${i}].medicine`]} />
                </div>
                <div>
                  <Field label={t.visits.dose} name={`md-${i}`} value={p.dose} onChange={(e) => setLine(i, { dose: e.target.value })} />
                  <Errors errors={errors[`prescription[${i}].dose`]} />
                </div>
                <div>
                  <Field label={t.visits.frequency} name={`mf-${i}`} value={p.frequency} onChange={(e) => setLine(i, { frequency: e.target.value })} />
                  <Errors errors={errors[`prescription[${i}].frequency`]} />
                </div>
                <div>
                  <Field label={t.visits.durationDays} name={`mn-${i}`} inputMode="numeric" value={p.durationDays} onChange={(e) => setLine(i, { durationDays: e.target.value })} />
                  <Errors errors={errors[`prescription[${i}].durationDays`]} />
                </div>
              </div>
              <Field label={t.visits.instructions} name={`mi-${i}`} value={p.instructions} onChange={(e) => setLine(i, { instructions: e.target.value })} />
              {(allergy || p.allergyOverrideReason) && (
                <div className="rounded-md bg-amber-50 p-3 dark:bg-amber-950">
                  <Errors errors={allergy} />
                  <Field label={t.visits.allergyOverride} name={`mo-${i}`} value={p.allergyOverrideReason}
                    onChange={(e) => setLine(i, { allergyOverrideReason: e.target.value })} />
                </div>
              )}
              <div>
                <Button type="button" variant="ghost" onClick={() => set({ prescription: draft.prescription.filter((_, j) => j !== i) })}>{t.visits.remove}</Button>
              </div>
            </div>
          );
        })}
        <Errors errors={errors.prescription} />
        <div><Button type="button" variant="secondary" onClick={() => set({ prescription: [...draft.prescription, emptyLine] })}>{t.visits.addMedicine}</Button></div>
      </Section>

      <TextAreaField label={t.visits.advice} name="v-advice" rows={3} value={draft.adviceToPatient}
        onChange={(e) => set({ adviceToPatient: e.target.value })} errors={errors.adviceToPatient} />
      <div className="grid gap-3 sm:grid-cols-[12rem_1fr]">
        <Field label={t.visits.followUpDate} name="v-followUpDate" type="date" value={draft.followUpDate}
          onChange={(e) => set({ followUpDate: e.target.value })} errors={errors.followUpDate} />
        <Field label={t.visits.followUpNote} name="v-followUpNote" value={draft.followUpNote}
          onChange={(e) => set({ followUpNote: e.target.value })} errors={errors.followUpNote} />
      </div>

      <div className="flex flex-wrap gap-2">
        <SubmitButton name="intent" value="save" variant="secondary">{t.visits.save}</SubmitButton>
        <SubmitButton name="intent" value="sign" confirmMessage={t.visits.signConfirm}>{t.visits.sign}</SubmitButton>
      </div>
    </form>
  );
}
