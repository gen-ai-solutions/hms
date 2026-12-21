"use client";

import { useActionState, useState } from "react";
import { Field, SelectField } from "@/components/ui";
import { FormMessage, SubmitButton } from "@/components/ui/forms";
import type { Messages } from "@/i18n";
import { initialFormState, type FormState } from "@/lib/api/problem";
import type { HospitalDetails } from "@/lib/api/types";

type Action = (state: FormState, form: FormData) => Promise<FormState>;
type T = { platform: Messages["platform"]; common: Messages["common"] };

export const planOptions = [
  { value: "Basic", label: "Basic" },
  { value: "Standard", label: "Standard" },
  { value: "Premium", label: "Premium" },
];

/** Create (no hospital) or edit (with hospital). The address name can only be set once. */
export function HospitalDetailsForm({ action, t, hospital }: { action: Action; t: T; hospital?: HospitalDetails }) {
  const [state, formAction] = useActionState(action, initialFormState);
  const e = state.fieldErrors ?? {};
  return (
    <form action={formAction} className="grid gap-4 sm:grid-cols-2">
      <div className="sm:col-span-2">
        <FormMessage state={state} success={hospital ? t.common.saved : undefined} />
      </div>
      <Field label={t.platform.name} name="name" defaultValue={hospital?.name} required errors={e.name} />
      {hospital ? (
        <Field label={t.platform.slug} name="slug" defaultValue={hospital.slug} disabled />
      ) : (
        <Field label={t.platform.slug} name="slug" hint={t.platform.slugHint} required pattern="[a-z0-9-]{3,40}" errors={e.slug} />
      )}
      {!hospital && <SelectField label={t.platform.plan} name="plan" options={planOptions} defaultValue="Basic" errors={e.plan} />}
      <Field
        label={t.platform.timeZone}
        name="timeZoneId"
        defaultValue={hospital?.timeZoneId ?? "Asia/Karachi"}
        hint={t.platform.timeZoneHint}
        errors={e.timeZoneId}
      />
      <Field label={t.platform.contactPhone} name="contactPhone" type="tel" defaultValue={hospital?.contactPhone ?? ""} errors={e.contactPhone} />
      <Field label={t.platform.contactEmail} name="contactEmail" type="email" defaultValue={hospital?.contactEmail ?? ""} errors={e.contactEmail} />
      <Field label={t.platform.address} name="address" defaultValue={hospital?.address ?? ""} errors={e.address} />
      <Field label={t.platform.city} name="city" defaultValue={hospital?.city ?? ""} errors={e.city} />
      <div className="sm:col-span-2">
        <SubmitButton pendingText={t.common.saving}>{hospital ? t.common.save : t.platform.newHospital}</SubmitButton>
      </div>
    </form>
  );
}

export function PlanForm({ action, t, hospital }: { action: Action; t: T; hospital: HospitalDetails }) {
  const [state, formAction] = useActionState(action, initialFormState);
  const [useDefaults, setUseDefaults] = useState(false);
  const e = state.fieldErrors ?? {};
  return (
    <form action={formAction} className="grid gap-4 sm:grid-cols-3">
      <div className="sm:col-span-3">
        <FormMessage state={state} success={t.common.saved} />
        <p className="text-sm text-zinc-500">{t.platform.planHint}</p>
      </div>
      <SelectField label={t.platform.plan} name="plan" options={planOptions} defaultValue={hospital.plan} />
      <label className="flex items-center gap-2 self-end pb-2 text-sm sm:col-span-2">
        <input type="checkbox" name="useDefaults" checked={useDefaults} onChange={(ev) => setUseDefaults(ev.target.checked)} />
        {t.platform.useDefaults}
      </label>
      {(["maxDoctors", "maxStaff", "maxMonthlyAppointments"] as const).map((key) => (
        <Field
          key={key}
          label={t.platform[key]}
          name={key}
          type="number"
          min={1}
          placeholder={t.common.unlimited}
          defaultValue={hospital.limits[key] ?? ""}
          disabled={useDefaults}
          errors={e[key]}
        />
      ))}
      <div className="sm:col-span-3">
        <SubmitButton pendingText={t.common.saving}>{t.common.save}</SubmitButton>
      </div>
    </form>
  );
}

/** One button per allowed status change, each confirmed first. */
export function StatusActions({
  t,
  hospital,
  pause,
  resume,
  remove,
}: {
  t: T;
  hospital: HospitalDetails;
  pause: (state: FormState) => Promise<FormState>;
  resume: (state: FormState) => Promise<FormState>;
  remove: (state: FormState) => Promise<FormState>;
}) {
  const [pauseState, pauseAction] = useActionState(pause, initialFormState);
  const [resumeState, resumeAction] = useActionState(resume, initialFormState);
  const [removeState, removeAction] = useActionState(remove, initialFormState);
  const message = [pauseState, resumeState, removeState].find((s) => s.message);
  return (
    <div className="flex flex-col gap-3">
      {message && <FormMessage state={message} />}
      <div className="flex flex-wrap gap-2">
        {hospital.status === "Active" && (
          <form action={pauseAction}>
            <SubmitButton variant="secondary" confirmMessage={t.platform.pauseConfirm}>
              {t.platform.pause}
            </SubmitButton>
          </form>
        )}
        {hospital.status === "Paused" && (
          <form action={resumeAction}>
            <SubmitButton variant="secondary">{t.platform.resume}</SubmitButton>
          </form>
        )}
        {hospital.status !== "Removed" && (
          <form action={removeAction}>
            <SubmitButton variant="danger" confirmMessage={t.platform.removeConfirm}>
              {t.platform.remove}
            </SubmitButton>
          </form>
        )}
      </div>
    </div>
  );
}
