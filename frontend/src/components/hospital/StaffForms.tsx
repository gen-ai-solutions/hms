"use client";

import { useActionState } from "react";
import { Alert, Field, SelectField } from "@/components/ui";
import { FormMessage, SubmitButton } from "@/components/ui/forms";
import { fill, type Messages } from "@/i18n";
import { initialFormState, type FormState } from "@/lib/api/problem";
import type { StaffSummary } from "@/lib/api/types";

type Action = (state: FormState, form: FormData) => Promise<FormState>;
type T = Pick<Messages, "staff" | "roles" | "hospitalAuth" | "login" | "common" | "twoStep">;

const roles = ["Doctor", "Manager", "Management"] as const;

/** Shows a temporary password once, large and easy to read out or copy. */
export function TemporaryPassword({ text, password }: { text: string; password: string }) {
  return (
    <Alert tone="good">
      <p>{text}</p>
      <p className="mt-2 font-mono text-lg font-semibold tracking-wide select-all" data-testid="temporary-password">
        {password}
      </p>
    </Alert>
  );
}

export function CreateStaffForm({ action, t }: { action: Action; t: T }) {
  const [state, formAction] = useActionState(action, initialFormState);
  const e = state.fieldErrors ?? {};
  if (state.ok && state.data) {
    return (
      <div className="flex flex-col gap-4">
        <TemporaryPassword
          text={fill(t.staff.tempPasswordBody, { name: state.data.name })}
          password={state.data.temporaryPassword}
        />
        <a href="" className="text-sm font-medium text-sky-700 hover:underline">
          {t.staff.add}
        </a>
      </div>
    );
  }

  return (
    <form action={formAction} className="flex max-w-lg flex-col gap-4" noValidate>
      <FormMessage state={state} />
      <Field label={t.staff.name} name="fullName" required errors={e.fullName} />
      <Field label={t.login.phone} name="phone" type="tel" inputMode="tel" hint={t.login.phoneHint} required errors={e.phone} />
      <SelectField
        label={t.staff.role}
        name="role"
        defaultValue="Doctor"
        errors={e.role}
        options={roles.map((r) => ({ value: r, label: t.roles[r] }))}
      />
      <Field label={`${t.hospitalAuth.email} (${t.common.optional})`} name="email" type="email" errors={e.email} />
      <SubmitButton pendingText={t.staff.creating}>{t.staff.create}</SubmitButton>
    </form>
  );
}

export function EditStaffForm({ action, t, staff }: { action: Action; t: T; staff: StaffSummary }) {
  const [state, formAction] = useActionState(action, initialFormState);
  const e = state.fieldErrors ?? {};
  return (
    <form action={formAction} className="flex max-w-lg flex-col gap-4" noValidate>
      <FormMessage state={state} success={t.common.saved} />
      <Field label={t.staff.name} name="fullName" defaultValue={staff.fullName} required errors={e.fullName} />
      <SelectField
        label={t.staff.role}
        name="role"
        defaultValue={staff.role}
        errors={e.role}
        hint={t.staff.roleChangeNote}
        options={roles.map((r) => ({ value: r, label: t.roles[r] }))}
      />
      <Field label={`${t.hospitalAuth.email} (${t.common.optional})`} name="email" type="email" defaultValue={staff.email ?? ""} errors={e.email} />
      <div>
        <SubmitButton pendingText={t.common.saving}>{t.common.save}</SubmitButton>
      </div>
    </form>
  );
}

export function StaffActions({
  t,
  staff,
  disable,
  enable,
  resetPassword,
  resetTwoStep,
}: {
  t: T;
  staff: StaffSummary;
  disable: (state: FormState) => Promise<FormState>;
  enable: (state: FormState) => Promise<FormState>;
  resetPassword: (state: FormState) => Promise<FormState>;
  resetTwoStep: (state: FormState) => Promise<FormState>;
}) {
  const [statusState, statusAction] = useActionState(staff.isActive ? disable : enable, initialFormState);
  const [resetState, resetAction] = useActionState(resetPassword, initialFormState);
  const [twoStepState, twoStepAction] = useActionState(resetTwoStep, initialFormState);
  return (
    <div className="flex flex-col gap-4">
      <FormMessage state={statusState} />
      <FormMessage state={resetState} />
      <FormMessage state={twoStepState} success={fill(t.twoStep.resetDone, { name: staff.fullName })} />
      {resetState.ok && resetState.data && (
        <TemporaryPassword
          text={fill(t.staff.resetPasswordBody, { name: resetState.data.name })}
          password={resetState.data.temporaryPassword}
        />
      )}
      <div className="flex flex-wrap gap-3">
        <form action={statusAction}>
          {staff.isActive ? (
            <SubmitButton variant="danger" confirmMessage={t.staff.disableConfirm}>
              {t.staff.disable}
            </SubmitButton>
          ) : (
            <SubmitButton variant="secondary">{t.staff.enable}</SubmitButton>
          )}
        </form>
        {staff.isActive && (
          <form action={resetAction}>
            <SubmitButton variant="secondary" confirmMessage={t.staff.resetConfirm}>
              {t.staff.resetPassword}
            </SubmitButton>
          </form>
        )}
        {staff.twoStepEnabled && (
          <form action={twoStepAction}>
            <SubmitButton variant="secondary" confirmMessage={t.twoStep.resetConfirm}>
              {t.twoStep.reset}
            </SubmitButton>
          </form>
        )}
      </div>
    </div>
  );
}
