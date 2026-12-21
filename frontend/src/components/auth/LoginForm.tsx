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

/**
 * Phone number and password, then (for accounts with two-step login) the code from the
 * authenticator app. Used by the platform and every hospital.
 */
export function LoginForm({ action, messages, notice }: Props) {
  const [state, formAction] = useActionState(action, initialFormState);
  const challenge = state.data?.challenge;

  if (challenge) {
    return (
      <form action={formAction} className="flex flex-col gap-4" noValidate>
        <p className="text-sm">{messages.codeTitle}</p>
        <FormMessage state={state} />
        <input type="hidden" name="challenge" value={challenge} />
        <Field
          label={messages.code}
          name="code"
          inputMode="numeric"
          autoComplete="one-time-code"
          autoFocus
          hint={messages.codeHint}
          required
          errors={state.fieldErrors?.code}
        />
        <SubmitButton pendingText={messages.verifying}>{messages.verify}</SubmitButton>
        {/* A plain link back to the empty form, which forgets the challenge. */}
        <a href="" className="text-center text-sm text-sky-700 hover:underline">
          {messages.startAgain}
        </a>
      </form>
    );
  }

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
