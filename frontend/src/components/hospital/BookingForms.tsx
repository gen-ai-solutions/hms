"use client";

import { Field, SelectField } from "@/components/ui";
import { ActionForm } from "@/components/ui/ActionForm";
import { SlotPicker } from "@/components/hospital/SlotPicker";
import { TemporaryPassword } from "@/components/hospital/StaffForms";
import type { Messages } from "@/i18n";
import type { FormState } from "@/lib/api/problem";
import type { DoctorSlots, PatientProfile } from "@/lib/api/types";
import { useActionState } from "react";
import { initialFormState } from "@/lib/api/problem";
import { FormMessage, SubmitButton } from "@/components/ui/forms";

type Action = (state: FormState, form: FormData) => Promise<FormState>;
type T = Pick<Messages, "booking" | "common" | "hospitalAuth" | "login" | "sex">;

/** A patient books: time, for whom, reason. */
export function BookForm({ action, slots, patients, t }: { action: Action; slots: DoctorSlots; patients: PatientProfile[]; t: T }) {
  return (
    <ActionForm action={action} submitLabel={t.booking.book} pendingLabel={t.booking.booking} className="flex flex-col gap-5">
      {(state) => (
        <>
          <SlotPicker slots={slots} t={t} errors={state.fieldErrors?.startsAt} />
          {patients.length > 1 ? (
            <SelectField label={t.booking.forWhom} name="patientId" defaultValue={patients[0]?.id}
              options={patients.map((p) => ({ value: p.id, label: p.fullName }))} />
          ) : (
            <input type="hidden" name="patientId" value={patients[0]?.id ?? ""} />
          )}
          <Field label={t.booking.reason} name="reason" hint={t.booking.reasonHint} errors={state.fieldErrors?.reason} />
        </>
      )}
    </ActionForm>
  );
}

/** Pick a new time (patient or desk moving an appointment). */
export function RescheduleForm({ action, slots, t }: { action: Action; slots: DoctorSlots; t: T }) {
  return (
    <ActionForm action={action} submitLabel={t.booking.move} pendingLabel={t.booking.booking} className="flex flex-col gap-5">
      {(state) => <SlotPicker slots={slots} t={t} errors={state.fieldErrors?.startsAt} />}
    </ActionForm>
  );
}

/** The desk books: time and reason (the patient is already chosen). */
export function DeskBookForm({ action, slots, t }: { action: Action; slots: DoctorSlots; t: T }) {
  return (
    <ActionForm action={action} submitLabel={t.booking.book} pendingLabel={t.booking.booking} className="flex flex-col gap-5">
      {(state) => (
        <>
          <SlotPicker slots={slots} t={t} errors={state.fieldErrors?.startsAt} />
          <Field label={t.booking.reason} name="reason" errors={state.fieldErrors?.reason} />
        </>
      )}
    </ActionForm>
  );
}

export function DeskRegisterForm({ action, t }: { action: Action; t: T }) {
  return (
    <ActionForm action={action} submitLabel={t.booking.register} pendingLabel={t.common.saving}>
      {(state) => {
        const e = state.fieldErrors ?? {};
        return (
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label={t.hospitalAuth.fullName} name="fullName" required errors={e.fullName} />
            <Field label={t.login.phone} name="phone" type="tel" required errors={e.phone} />
            <Field label={t.hospitalAuth.dateOfBirth} name="dateOfBirth" type="date" required errors={e.dateOfBirth} />
            <SelectField label={t.hospitalAuth.sex} name="sex" defaultValue="" errors={e.sex}
              options={[{ value: "", label: "—" }, ...(["Female", "Male", "Other", "Unknown"] as const).map((v) => ({ value: v, label: t.sex[v] }))]} />
          </div>
        );
      }}
    </ActionForm>
  );
}

/** Resets a patient's online password, or gives a desk-registered patient a login, and shows the temporary password once. */
export function ResetPatientPassword({ action, t, label = t.booking.resetPassword, confirm = t.booking.resetPasswordConfirm }: {
  action: (state: FormState) => Promise<FormState>;
  t: T;
  label?: string;
  confirm?: string;
}) {
  const [state, formAction] = useActionState(action, initialFormState);
  return (
    <div className="flex flex-col gap-3">
      <FormMessage state={state} />
      {state.ok && state.data ? (
        <TemporaryPassword text={t.booking.resetPasswordBody} password={state.data.temporaryPassword} />
      ) : (
        <form action={formAction}>
          <SubmitButton variant="secondary" confirmMessage={confirm}>{label}</SubmitButton>
        </form>
      )}
    </div>
  );
}

