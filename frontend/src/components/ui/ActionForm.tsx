"use client";

import { useActionState, type ReactNode } from "react";
import { FormMessage, SubmitButton } from "./forms";
import { initialFormState, type FormState } from "@/lib/api/problem";

/**
 * A form wired to a server action, with its success or error message and submit button.
 * `children` receives the form state so fields can show their own errors.
 */
export function ActionForm({
  action,
  children,
  submitLabel,
  pendingLabel,
  success,
  className = "flex flex-col gap-4",
  variant,
  confirmMessage,
}: {
  action: (state: FormState, form: FormData) => Promise<FormState>;
  children?: (state: FormState) => ReactNode;
  submitLabel: string;
  pendingLabel?: string;
  success?: ReactNode;
  className?: string;
  variant?: "primary" | "secondary" | "danger" | "ghost";
  confirmMessage?: string;
}) {
  const [state, formAction] = useActionState(action, initialFormState);
  return (
    <form action={formAction} className={className} noValidate>
      <FormMessage state={state} success={success} />
      {children?.(state)}
      <div>
        <SubmitButton pendingText={pendingLabel} variant={variant} confirmMessage={confirmMessage}>
          {submitLabel}
        </SubmitButton>
      </div>
    </form>
  );
}
