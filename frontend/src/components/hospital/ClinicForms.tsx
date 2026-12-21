"use client";

import { useEffect, useId } from "react";
import { useRouter } from "next/navigation";
import { Field, SelectField } from "@/components/ui";
import { ActionForm } from "@/components/ui/ActionForm";
import { fill, type Messages } from "@/i18n";
import type { FormState } from "@/lib/api/problem";
import { paymentMethods } from "@/lib/api/types";

type Action = (state: FormState, form: FormData) => Promise<FormState>;
type T = Pick<Messages, "clinic" | "booking" | "common">;

function methodOptions(t: T, withNotYet: boolean) {
  const methods = paymentMethods.map((m) => ({ value: m, label: t.clinic[`method_${m}`] }));
  return withNotYet ? [{ value: "", label: t.clinic.notYet }, ...methods] : methods;
}

/** Check-in at the desk, optionally taking the fee at the same time. */
export function CheckInForm({ action, t, feeUnpaid }: { action: Action; t: T; feeUnpaid: boolean }) {
  const id = useId();
  return (
    <ActionForm action={action} submitLabel={t.clinic.checkIn} className="flex flex-wrap items-end gap-2">
      {() =>
        feeUnpaid ? <SelectField id={id} label={t.clinic.payNow} name="payWith" options={methodOptions(t, true)} defaultValue="" /> : null
      }
    </ActionForm>
  );
}

export function PaymentForm({ action, t }: { action: Action; t: T }) {
  const id = useId();
  return (
    <ActionForm action={action} submitLabel={t.clinic.takePayment} variant="secondary" className="flex flex-wrap items-end gap-2">
      {(state) => <SelectField id={id} label={t.clinic.method} name="method" options={methodOptions(t, false)} errors={state.fieldErrors?.method} />}
    </ActionForm>
  );
}

export function WaiveForm({ action, t }: { action: Action; t: T }) {
  const id = useId();
  return (
    <ActionForm action={action} submitLabel={t.clinic.waive} variant="ghost" className="flex flex-wrap items-end gap-2">
      {(state) => <Field id={id} label={t.clinic.waiveReason} name="note" required errors={state.fieldErrors?.note} />}
    </ActionForm>
  );
}

export function SweepNoShows({ action, t }: { action: (state: FormState) => Promise<FormState>; t: T }) {
  return (
    <ActionForm action={action} submitLabel={t.clinic.sweep} variant="secondary" confirmMessage={t.clinic.sweepConfirm} className="flex flex-col gap-2">
      {(state) => (state.ok && state.data ? <p className="text-sm text-emerald-700">{fill(t.clinic.sweepDone, { count: state.data.count })}</p> : null)}
    </ActionForm>
  );
}

export function WalkInForm({ action, t, doctors }: { action: Action; t: T; doctors: { id: string; fullName: string; departmentName: string }[] }) {
  return (
    <ActionForm action={action} submitLabel={t.clinic.walkIn}>
      {(state) => (
        <>
          {state.ok && state.data && (
            <p role="status" className="rounded-md bg-emerald-50 p-3 text-sm text-emerald-800 dark:bg-emerald-950 dark:text-emerald-200">
              {fill(t.clinic.walkInAdded, { number: state.data.token, doctor: state.data.doctor })}
            </p>
          )}
          <SelectField label={t.booking.doctor} name="doctorId" id="walkInDoctor" errors={state.fieldErrors?.doctorId}
            options={doctors.map((d) => ({ value: d.id, label: `${d.fullName} · ${d.departmentName}` }))} />
          <Field label={t.booking.reason} name="reason" id="walkInReason" />
          <SelectField label={t.clinic.payNow} name="payWith" id="walkInPay" options={methodOptions(t, true)} defaultValue="" />
        </>
      )}
    </ActionForm>
  );
}

/** Re-reads the page from the server every so often, for screens left open all day. */
export function AutoRefresh({ seconds }: { seconds: number }) {
  const router = useRouter();
  useEffect(() => {
    const timer = setInterval(() => router.refresh(), seconds * 1000);
    return () => clearInterval(timer);
  }, [router, seconds]);
  return null;
}
