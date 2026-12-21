"use client";

import { useActionState } from "react";
import { Field } from "@/components/ui";
import { FormMessage, SubmitButton } from "@/components/ui/forms";
import type { Messages } from "@/i18n";
import { initialFormState, type FormState } from "@/lib/api/problem";

type Props = {
  action: (state: FormState, form: FormData) => Promise<FormState>;
  messages: Messages["login"];
  notice?: string;
};

/** Phone number and password. Used by the platform and every hospital. */
export function LoginForm({ action, messages, notice }: Props) {
  const [state, formAction] = useActionState(action, initialFormState);
  return (
    <form action={formAction} className="flex flex-col gap-4" noValidate>
      {notice && !state.message && <p className="rounded-lg bg-amber-50 px-4 py-3 text-sm text-amber-800">{notice}</p>}
      <FormMessage state={state} />
      <Field
        label={messages.phone}
        name="phone"
        type="tel"
        inputMode="tel"
        autoComplete="username"
        hint={messages.phoneHint}
        required
        errors={state.fieldErrors?.phone}
      />
      <Field
        label={messages.password}
        name="password"
        type="password"
        autoComplete="current-password"
        required
        errors={state.fieldErrors?.password}
      />
      <SubmitButton pendingText={messages.submitting}>{messages.submit}</SubmitButton>
    </form>
  );
}
