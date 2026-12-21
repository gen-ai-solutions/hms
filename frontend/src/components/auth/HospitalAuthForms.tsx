"use client";

import { useActionState } from "react";
import { Field, SelectField } from "@/components/ui";
import { FormMessage, SubmitButton } from "@/components/ui/forms";
import type { Messages } from "@/i18n";
import { initialFormState, type FormState } from "@/lib/api/problem";

type Action = (state: FormState, form: FormData) => Promise<FormState>;
type T = Pick<Messages, "hospitalAuth" | "login" | "account" | "sex" | "common">;

export function RegisterForm({ action, t }: { action: Action; t: T }) {
  const [state, formAction] = useActionState(action, initialFormState);
  const e = state.fieldErrors ?? {};
  return (
    <form action={formAction} className="flex flex-col gap-4" noValidate>
      <FormMessage state={state} />
      <Field label={t.hospitalAuth.fullName} name="fullName" autoComplete="name" required errors={e.fullName} />
      <Field
        label={t.login.phone}
        name="phone"
        type="tel"
        inputMode="tel"
        autoComplete="tel"
        hint={t.login.phoneHint}
        required
        errors={e.phone}
      />
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={t.hospitalAuth.dateOfBirth} name="dateOfBirth" type="date" required errors={e.dateOfBirth} />
        <SelectField
          label={t.hospitalAuth.sex}
          name="sex"
          defaultValue=""
          errors={e.sex}
          options={[
            { value: "", label: "—" },
            ...(["Female", "Male", "Other", "Unknown"] as const).map((v) => ({ value: v, label: t.sex[v] })),
          ]}
        />
      </div>
      <Field
        label={`${t.hospitalAuth.email} (${t.common.optional})`}
        name="email"
        type="email"
        autoComplete="email"
        errors={e.email}
      />
      <Field
        label={t.hospitalAuth.password}
        name="password"
        type="password"
        autoComplete="new-password"
        hint={t.account.newPasswordHint}
        required
        errors={e.password}
      />
      <SubmitButton pendingText={t.hospitalAuth.registering}>{t.hospitalAuth.register}</SubmitButton>
    </form>
  );
}

export function ForgotPasswordForm({ action, t }: { action: Action; t: T }) {
  const [state, formAction] = useActionState(action, initialFormState);
  return (
    <form action={formAction} className="flex flex-col gap-4" noValidate>
      <FormMessage state={state} />
      <Field
        label={t.login.phone}
        name="phone"
        type="tel"
        inputMode="tel"
        autoComplete="username"
        hint={t.login.phoneHint}
        required
        errors={state.fieldErrors?.phone}
      />
      <SubmitButton pendingText={t.hospitalAuth.sending}>{t.hospitalAuth.sendCode}</SubmitButton>
    </form>
  );
}

export function ResetPasswordForm({ action, t, phone }: { action: Action; t: T; phone?: string }) {
  const [state, formAction] = useActionState(action, initialFormState);
  const e = state.fieldErrors ?? {};
  return (
    <form action={formAction} className="flex flex-col gap-4" noValidate>
      <FormMessage state={state} />
      <Field label={t.login.phone} name="phone" type="tel" inputMode="tel" autoComplete="username" defaultValue={phone} required errors={e.phone} />
      <Field
        label={t.hospitalAuth.code}
        name="code"
        inputMode="numeric"
        autoComplete="one-time-code"
        pattern="[0-9]{6}"
        maxLength={6}
        required
        errors={e.code}
      />
      <Field
        label={t.account.newPassword}
        name="newPassword"
        type="password"
        autoComplete="new-password"
        hint={t.account.newPasswordHint}
        required
        errors={e.newPassword}
      />
      <SubmitButton pendingText={t.common.saving}>{t.hospitalAuth.reset}</SubmitButton>
    </form>
  );
}
