"use client";

import { useFormStatus } from "react-dom";
import type { ComponentProps, ReactNode } from "react";
import { Alert, Button, type ButtonVariant } from "./index";
import type { FormState } from "@/lib/api/problem";

/** A submit button that disables itself while its form is being sent (no double submits). */
export function SubmitButton({
  children,
  pendingText,
  variant = "primary",
  confirmMessage,
  ...props
}: ComponentProps<"button"> & { pendingText?: string; variant?: ButtonVariant; confirmMessage?: string }) {
  const { pending } = useFormStatus();
  return (
    <Button
      type="submit"
      variant={variant}
      disabled={pending || props.disabled}
      aria-busy={pending}
      onClick={(event) => {
        if (confirmMessage && !window.confirm(confirmMessage)) event.preventDefault();
      }}
      {...props}
    >
      {pending ? (pendingText ?? children) : children}
    </Button>
  );
}

/** Shows a form's overall success or error message. */
export function FormMessage({ state, success }: { state: FormState; success?: ReactNode }) {
  if (state.ok && success) return <Alert tone="good">{success}</Alert>;
  if (!state.ok && state.message) return <Alert tone="bad">{state.message}</Alert>;
  return null;
}
