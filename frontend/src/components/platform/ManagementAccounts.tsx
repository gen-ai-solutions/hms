"use client";

import { useActionState } from "react";
import { Badge, EmptyState, Field } from "@/components/ui";
import { FormMessage, SubmitButton } from "@/components/ui/forms";
import { TemporaryPassword } from "@/components/hospital/StaffForms";
import { fill, type Messages } from "@/i18n";
import { initialFormState, type FormState } from "@/lib/api/problem";
import type { StaffSummary } from "@/lib/api/types";
import { formatPhone } from "@/lib/format";

type T = Pick<Messages, "platformAccounts" | "staff" | "login" | "hospitalAuth" | "common">;

export function ManagementAccounts({
  t,
  accounts,
  action,
  canAdd,
}: {
  t: T;
  accounts: StaffSummary[];
  action: (state: FormState, form: FormData) => Promise<FormState>;
  canAdd: boolean;
}) {
  const [state, formAction] = useActionState(action, initialFormState);
  const e = state.fieldErrors ?? {};
  return (
    <div className="flex flex-col gap-4">
      <p className="text-sm text-zinc-600 dark:text-zinc-400">{t.platformAccounts.description}</p>
      {accounts.length === 0 ? (
        <EmptyState>{t.platformAccounts.none}</EmptyState>
      ) : (
        <ul className="flex flex-col gap-2 text-sm">
          {accounts.map((a) => (
            <li key={a.id} className="flex flex-wrap items-center gap-2">
              <span className="font-medium">{a.fullName}</span>
              <span dir="ltr" className="text-zinc-500">
                {formatPhone(a.phone)}
              </span>
              {!a.isActive && <Badge tone="bad">{t.staff.disabled}</Badge>}
              {a.mustChangePassword && <Badge tone="warn">{t.staff.mustChange}</Badge>}
            </li>
          ))}
        </ul>
      )}
      {state.ok && state.data && (
        <TemporaryPassword text={fill(t.staff.tempPasswordBody, { name: state.data.name })} password={state.data.temporaryPassword} />
      )}
      {canAdd && (
        <form action={formAction} className="grid gap-3 sm:grid-cols-[1fr_1fr_auto] sm:items-end" noValidate>
          <div className="sm:col-span-3">
            <FormMessage state={state} />
          </div>
          <Field label={t.staff.name} name="fullName" required errors={e.fullName} />
          <Field label={t.login.phone} name="phone" type="tel" inputMode="tel" required errors={e.phone} />
          <SubmitButton pendingText={t.staff.creating}>{t.platformAccounts.add}</SubmitButton>
        </form>
      )}
    </div>
  );
}
