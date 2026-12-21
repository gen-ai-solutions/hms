"use client";

import { useActionState } from "react";
import { Alert, Field, SelectField } from "@/components/ui";
import { FormMessage, SubmitButton } from "@/components/ui/forms";
import { fill, type Messages } from "@/i18n";
import { initialFormState, type FormState } from "@/lib/api/problem";
import type { Allergen, PatientProfile } from "@/lib/api/types";

type Action = (state: FormState, form: FormData) => Promise<FormState>;
type T = Pick<Messages, "records" | "hospitalAuth" | "sex" | "bloodGroup" | "severity" | "common" | "login">;

const sexes = ["Female", "Male", "Other", "Unknown"] as const;
const bloodGroups = ["APositive", "ANegative", "BPositive", "BNegative", "ABPositive", "ABNegative", "OPositive", "ONegative"] as const;
const severities = ["Unknown", "Mild", "Moderate", "Severe"] as const;

/** Errors from the API come keyed like "allergies[2]"; show them all above the allergy list. */
function allergyErrors(errors: Record<string, string[]>) {
  return Object.entries(errors)
    .filter(([key]) => key.startsWith("allergies") || key === "noKnownAllergies")
    .flatMap(([, messages]) => messages);
}

export function AddFamilyMemberForm({ action, t }: { action: Action; t: T }) {
  const [state, formAction] = useActionState(action, initialFormState);
  const e = state.fieldErrors ?? {};
  return (
    <form action={formAction} className="flex max-w-lg flex-col gap-4" noValidate>
      <FormMessage state={state} />
      <Field label={t.hospitalAuth.fullName} name="fullName" required errors={e.fullName} />
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={t.hospitalAuth.dateOfBirth} name="dateOfBirth" type="date" required errors={e.dateOfBirth} />
        <SelectField
          label={t.hospitalAuth.sex}
          name="sex"
          defaultValue=""
          errors={e.sex}
          options={[{ value: "", label: "—" }, ...sexes.map((v) => ({ value: v, label: t.sex[v] }))]}
        />
      </div>
      <Field label={t.records.phoneOptional} name="phone" type="tel" inputMode="tel" errors={e.phone} />
      <SubmitButton pendingText={t.common.saving}>{t.records.addMember}</SubmitButton>
    </form>
  );
}

export function PatientDetailsForm({
  action,
  t,
  patient,
  allergens,
}: {
  action: Action;
  t: T;
  patient: PatientProfile;
  allergens: Allergen[];
}) {
  const [state, formAction] = useActionState(action, initialFormState);
  const e = state.fieldErrors ?? {};
  const recorded = new Map(patient.allergies.map((a) => [a.code, a]));
  const others = patient.allergies.filter((a) => a.code === "other").map((a) => a.description).join(", ");
  const listed = allergens.filter((a) => a.code !== "other");

  return (
    <form action={formAction} className="flex flex-col gap-8" noValidate>
      <FormMessage state={state} success={t.records.saved} />

      <fieldset className="flex flex-col gap-4">
        <legend className="mb-2 text-base font-semibold">{t.records.personal}</legend>
        <Field label={t.hospitalAuth.fullName} name="fullName" defaultValue={patient.fullName} required errors={e.fullName} />
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label={t.records.phone} name="phone" type="tel" defaultValue={patient.phone} required errors={e.phone} />
          <Field label={`${t.hospitalAuth.email} (${t.common.optional})`} name="email" type="email" defaultValue={patient.email ?? ""} errors={e.email} />
          <Field label={t.hospitalAuth.dateOfBirth} name="dateOfBirth" type="date" defaultValue={patient.dateOfBirth} required errors={e.dateOfBirth} />
          <SelectField
            label={t.hospitalAuth.sex}
            name="sex"
            defaultValue={patient.sex}
            errors={e.sex}
            options={sexes.map((v) => ({ value: v, label: t.sex[v] }))}
          />
          <SelectField
            label={t.records.bloodGroup}
            name="bloodGroup"
            defaultValue={patient.bloodGroup ?? ""}
            errors={e.bloodGroup}
            options={[{ value: "", label: t.records.unknown }, ...bloodGroups.map((v) => ({ value: v, label: t.bloodGroup[v] }))]}
          />
        </div>
      </fieldset>

      <fieldset className="flex flex-col gap-3">
        <legend className="mb-1 text-base font-semibold">{t.records.allergies}</legend>
        <p className="text-sm text-zinc-500">{t.records.allergiesHint}</p>
        {allergyErrors(e).length > 0 && <Alert tone="bad">{allergyErrors(e).join(" ")}</Alert>}
        <label className="flex items-center gap-2 text-sm font-medium">
          <input type="checkbox" name="noKnownAllergies" defaultChecked={patient.noKnownAllergies} />
          {t.records.noKnownAllergies}
        </label>
        <div className="grid gap-2 sm:grid-cols-2">
          {listed.map((allergen) => (
            <div key={allergen.code} className="flex items-center justify-between gap-2 rounded-lg border border-zinc-200 px-3 py-2 dark:border-zinc-800">
              <label className="flex items-center gap-2 text-sm">
                <input type="checkbox" name={`allergy:${allergen.code}`} defaultChecked={recorded.has(allergen.code)} />
                {allergen.name}
              </label>
              <select
                name={`severity:${allergen.code}`}
                aria-label={`${t.records.severity}: ${allergen.name}`}
                defaultValue={recorded.get(allergen.code)?.severity ?? "Unknown"}
                className="rounded border border-zinc-300 bg-white px-1 py-0.5 text-xs dark:border-zinc-700 dark:bg-zinc-950"
              >
                {severities.map((s) => (
                  <option key={s} value={s}>
                    {t.severity[s]}
                  </option>
                ))}
              </select>
            </div>
          ))}
        </div>
        <Field label={t.records.otherAllergy} name="otherAllergy" defaultValue={others} />
      </fieldset>

      <fieldset className="flex flex-col gap-4">
        <legend className="mb-2 text-base font-semibold">{t.records.emergencyContact}</legend>
        <div className="grid gap-4 sm:grid-cols-3">
          <Field label={t.records.contactName} name="contactName" defaultValue={patient.emergencyContact?.name ?? ""} errors={e["emergencyContact.name"]} />
          <Field
            label={t.records.contactRelationship}
            name="contactRelationship"
            defaultValue={patient.emergencyContact?.relationship ?? ""}
            errors={e["emergencyContact.relationship"]}
          />
          <Field
            label={t.records.contactPhone}
            name="contactPhone"
            type="tel"
            defaultValue={patient.emergencyContact?.phone ?? ""}
            errors={e["emergencyContact.phone"]}
          />
        </div>
      </fieldset>

      <fieldset className="flex flex-col gap-4">
        <legend className="mb-2 text-base font-semibold">{t.records.nationalId}</legend>
        {patient.nationalIdMasked && <p className="text-sm">{fill(t.records.nationalIdOnFile, { masked: patient.nationalIdMasked })}</p>}
        <Field label={t.records.nationalId} name="nationalId" hint={t.records.nationalIdHint} inputMode="numeric" errors={e.nationalId} />
        {patient.nationalIdMasked && (
          <label className="flex items-center gap-2 text-sm">
            <input type="checkbox" name="removeNationalId" />
            {t.records.removeNationalId}
          </label>
        )}
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" name="receiveReminders" defaultChecked={patient.receiveReminders} />
          {t.records.reminders}
        </label>
      </fieldset>

      <div>
        <SubmitButton pendingText={t.common.saving}>{t.common.save}</SubmitButton>
      </div>
    </form>
  );
}
