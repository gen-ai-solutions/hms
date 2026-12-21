"use client";

import { useActionState } from "react";
import { Field } from "@/components/ui";
import { FormMessage, SubmitButton } from "@/components/ui/forms";
import type { Messages } from "@/i18n";
import { initialFormState, type FormState } from "@/lib/api/problem";

type Props = {
  action: (state: FormState, form: FormData) => Promise<FormState>;
  messages: Messages["account"];
  pendingText: string;
};

export function ChangePasswordForm({ action, messages, pendingText }: Props) {
  const [state, formAction] = useActionState(action, initialFormState);
  return (
    <form action={formAction} className="flex max-w-md flex-col gap-4">
      <FormMessage state={state} success={messages.passwordChanged} />
      <Field
        label={messages.currentPassword}
        name="currentPassword"
        type="password"
        autoComplete="current-password"
        required
        errors={state.fieldErrors?.currentPassword}
      />
      <Field
        label={messages.newPassword}
        name="newPassword"
        type="password"
        autoComplete="new-password"
        minLength={8}
        hint={messages.newPasswordHint}
        required
        errors={state.fieldErrors?.newPassword}
      />
      <SubmitButton pendingText={pendingText}>{messages.changePassword}</SubmitButton>
    </form>
  );
}
