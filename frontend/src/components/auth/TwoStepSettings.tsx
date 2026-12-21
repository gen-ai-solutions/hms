"use client";

import { useActionState } from "react";
import { Field } from "@/components/ui";
import { ActionForm } from "@/components/ui/ActionForm";
import { FormMessage, SubmitButton } from "@/components/ui/forms";
import type { Messages } from "@/i18n";
import { initialFormState, type FormState } from "@/lib/api/problem";

type Action = (state: FormState, form: FormData) => Promise<FormState>;

/** The recovery codes, shown once, in a box that prints well. */
export function RecoveryCodeList({ codes, messages }: { codes: string; messages: Messages["twoStep"] }) {
  return (
    <div className="rounded-lg border border-amber-300 bg-amber-50 p-4 dark:border-amber-800 dark:bg-amber-950" data-testid="recovery-codes">
      <h3 className="font-semibold">{messages.codesTitle}</h3>
      <p className="mt-1 text-sm">{messages.codesHelp}</p>
      <ul className="mt-3 grid grid-cols-2 gap-2 font-mono text-sm" dir="ltr">
        {codes.split("\n").map((c) => (
          <li key={c}>{c}</li>
        ))}
      </ul>
    </div>
  );
}

/**
 * Setting up two-step login: a key and QR code for the app, then a code from the app to prove
 * it works, then the recovery codes. The page stays as it is until the person leaves, so the
 * codes are not lost by a refresh of the status above.
 */
export function TwoStepSetupFlow({ start, enable, messages }: { start: Action; enable: Action; messages: Messages["twoStep"] }) {
  const [setup, startAction] = useActionState(start, initialFormState);
  const [done, enableAction] = useActionState(enable, initialFormState);

  if (done.ok && done.data?.codes) {
    return (
      <div className="flex flex-col gap-4">
        <p className="rounded-lg bg-emerald-50 px-4 py-3 text-sm text-emerald-800 dark:bg-emerald-950 dark:text-emerald-300" role="status">
          {messages.enabled}
        </p>
        <RecoveryCodeList codes={done.data.codes} messages={messages} />
      </div>
    );
  }

  if (!setup.ok || !setup.data?.sharedKey) {
    return (
      <form action={startAction} className="flex flex-col gap-3">
        <FormMessage state={setup} />
        <div>
          <SubmitButton>{messages.turnOn}</SubmitButton>
        </div>
      </form>
    );
  }

  return (
    <div className="flex flex-col gap-4 text-sm">
      <p>{messages.step1}</p>
      <p>{messages.step2}</p>
      <div className="flex flex-wrap items-start gap-6">
        {/* Drawn by the qrcode library from our own setup link; it contains no markup from users. */}
        <div className="h-44 w-44 rounded-lg bg-white p-2" aria-hidden="true" dangerouslySetInnerHTML={{ __html: setup.data.qrSvg ?? "" }} />
        <div className="flex flex-col gap-2">
          <p className="text-xs font-medium text-zinc-500">{messages.key}</p>
          <p className="font-mono text-base tracking-wide" dir="ltr" data-testid="two-step-key">{setup.data.sharedKey}</p>
          <a className="text-sky-700 hover:underline" href={setup.data.authenticatorUri}>{messages.openApp}</a>
        </div>
      </div>
      <p>{messages.step3}</p>
      <form action={enableAction} className="flex flex-col gap-3" noValidate>
        <FormMessage state={done} />
        <Field label={messages.code} name="code" inputMode="numeric" autoComplete="one-time-code" required errors={done.fieldErrors?.code} />
        <div>
          <SubmitButton pendingText={messages.confirming}>{messages.confirm}</SubmitButton>
        </div>
      </form>
    </div>
  );
}

/** With two-step login on: new recovery codes, or turn it off. Both need the password. */
export function TwoStepManage({ renew, disable, messages }: { renew: Action; disable: Action; messages: Messages["twoStep"] }) {
  const [renewed, renewAction] = useActionState(renew, initialFormState);
  return (
    <div className="flex flex-col gap-6">
      <form action={renewAction} className="flex flex-col gap-3" noValidate>
        <h3 className="font-semibold">{messages.newCodes}</h3>
        <p className="text-sm text-zinc-500">{messages.newCodesHelp}</p>
        <FormMessage state={renewed.ok ? initialFormState : renewed} />
        {renewed.ok && renewed.data?.codes ? (
          <RecoveryCodeList codes={renewed.data.codes} messages={messages} />
        ) : (
          <>
            <Field label={messages.password} name="password" type="password" autoComplete="current-password" required errors={renewed.fieldErrors?.password} />
            <div>
              <SubmitButton variant="secondary">{messages.newCodes}</SubmitButton>
            </div>
          </>
        )}
      </form>
      <ActionForm action={disable} submitLabel={messages.turnOff} variant="danger" success={messages.turnedOff}>
        {(state) => (
          <Field label={messages.password} name="password" type="password" autoComplete="current-password" id="disable-password" required errors={state.fieldErrors?.password} />
        )}
      </ActionForm>
    </div>
  );
}
