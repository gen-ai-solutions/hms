"use client";

import { useActionState, useId, useState } from "react";
import { Alert, Field, SelectField, TextAreaField } from "@/components/ui";
import { ActionForm } from "@/components/ui/ActionForm";
import { FormMessage, SubmitButton } from "@/components/ui/forms";
import { TemporaryPassword } from "@/components/hospital/StaffForms";
import { HoursEditor } from "@/components/hospital/HoursEditor";
import { fill, type Messages } from "@/i18n";
import { initialFormState, type FormState } from "@/lib/api/problem";
import type { DepartmentAdmin, DoctorAdmin, HospitalSettings, PersonRef, TimeRange } from "@/lib/api/types";

type Action = (state: FormState, form: FormData) => Promise<FormState>;
type T = Pick<Messages, "setup" | "hours" | "weekdays" | "common" | "staff" | "login" | "hospitalAuth">;

/** Field errors for a list field (openingHours[2], sessions[0]) shown together. */
function listErrors(errors: Record<string, string[]> | undefined, field: string) {
  return Object.entries(errors ?? {})
    .filter(([k]) => k === field || k.startsWith(`${field}[`))
    .flatMap(([, v]) => v);
}

function ListErrors({ state, field }: { state: FormState; field: string }) {
  const errors = listErrors(state.fieldErrors, field);
  return errors.length ? <Alert tone="bad">{errors.join(" ")}</Alert> : null;
}

export function SettingsForm({ action, t, settings }: { action: Action; t: T; settings: HospitalSettings }) {
  return (
    <ActionForm action={action} submitLabel={t.common.save} pendingLabel={t.common.saving} success={t.common.saved}>
      {(state) => (
        <>
          <ListErrors state={state} field="openingHours" />
          <HoursEditor name="openingHours" initial={settings.openingHours} t={t} label={t.setup.openingHours} />
          <p className="text-xs text-zinc-500">{t.setup.openingHoursHint}</p>
          <div className="grid gap-4 sm:grid-cols-3">
            <Field label={t.setup.cancellationCutoff} name="cancellationCutoffMinutes" type="number" min={0}
              defaultValue={settings.cancellationCutoffMinutes} errors={state.fieldErrors?.cancellationCutoffMinutes} />
            <Field label={t.setup.bookingWindow} name="bookingWindowDays" type="number" min={1} max={365}
              defaultValue={settings.bookingWindowDays} errors={state.fieldErrors?.bookingWindowDays} />
            <Field label={t.setup.minimumNotice} name="minimumNoticeMinutes" type="number" min={0}
              defaultValue={settings.minimumNoticeMinutes} errors={state.fieldErrors?.minimumNoticeMinutes} />
          </div>
          <label className="flex items-start gap-2 text-sm">
            <input type="checkbox" name="sendReminders" defaultChecked={settings.sendReminders} className="mt-1" />
            <span>
              {t.setup.sendReminders}
              <span className="block text-xs text-zinc-500">{t.setup.sendRemindersHint}</span>
            </span>
          </label>
        </>
      )}
    </ActionForm>
  );
}

export function HolidayForm({ action, t }: { action: Action; t: T }) {
  return (
    <ActionForm action={action} submitLabel={t.setup.addHoliday} className="grid gap-3 sm:grid-cols-[auto_1fr_auto] sm:items-end">
      {(state) => (
        <>
          <Field label={t.setup.holidayDate} name="date" type="date" required errors={state.fieldErrors?.date} />
          <Field label={t.setup.holidayName} name="name" required errors={state.fieldErrors?.name} />
        </>
      )}
    </ActionForm>
  );
}

export function DepartmentForm({ action, t, department }: { action: Action; t: T; department?: DepartmentAdmin }) {
  return (
    <ActionForm
      action={action}
      submitLabel={department ? t.common.save : t.setup.addDepartment}
      pendingLabel={t.common.saving}
      success={department ? t.common.saved : undefined}
    >
      {(state) => (
        <>
          <Field label={t.setup.departmentName} name="name" defaultValue={department?.name} required errors={state.fieldErrors?.name} />
          <TextAreaField label={`${t.setup.departmentDescription} (${t.common.optional})`} name="description"
            defaultValue={department?.description ?? ""} errors={state.fieldErrors?.description} />
          <ListErrors state={state} field="openingHours" />
          <HoursEditor name="openingHours" initial={department?.openingHours ?? null} t={t} label={t.setup.departmentHours} />
          <p className="text-xs text-zinc-500">{t.setup.departmentHoursHint}</p>
        </>
      )}
    </ActionForm>
  );
}

export function ManagersForm({ action, t, managers, chosen }: { action: Action; t: T; managers: PersonRef[]; chosen: PersonRef[] }) {
  if (managers.length === 0) return <p className="text-sm text-zinc-500">{t.setup.noManagers}</p>;
  const ids = new Set(chosen.map((m) => m.id));
  return (
    <ActionForm action={action} submitLabel={t.common.save} success={t.common.saved}>
      {() => (
        <>
          <p className="text-sm text-zinc-500">{t.setup.managersHint}</p>
          <div className="flex flex-col gap-2">
            {managers.map((m) => (
              <label key={m.id} className="flex items-center gap-2 text-sm">
                <input type="checkbox" name="managerIds" value={m.id} defaultChecked={ids.has(m.id)} />
                {m.fullName}
              </label>
            ))}
          </div>
        </>
      )}
    </ActionForm>
  );
}

function ProfileFields({ t, state, departments, doctor }: { t: T; state: FormState; departments: DepartmentAdmin[]; doctor?: DoctorAdmin }) {
  const e = state.fieldErrors ?? {};
  return (
    <>
      <SelectField label={t.setup.department} name="departmentId" defaultValue={doctor?.departmentId ?? departments[0]?.id}
        errors={e.departmentId} options={departments.filter((d) => d.isActive || d.id === doctor?.departmentId).map((d) => ({ value: d.id, label: d.name }))} />
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={t.setup.specialty} name="specialty" defaultValue={doctor?.specialty} required errors={e.specialty} />
        <Field label={`${t.setup.qualifications} (${t.common.optional})`} name="qualifications" defaultValue={doctor?.qualifications ?? ""} errors={e.qualifications} />
        <Field label={t.setup.registration} name="registrationNumber" defaultValue={doctor?.registrationNumber} required errors={e.registrationNumber} />
        <Field label={t.setup.fee} name="consultationFee" type="number" min={0} step={50} defaultValue={doctor?.consultationFee ?? 1500} required errors={e.consultationFee} />
        <Field label={t.setup.slotMinutes} name="slotMinutes" type="number" min={5} max={120} step={5} defaultValue={doctor?.slotMinutes ?? 15} errors={e.slotMinutes} />
      </div>
      <TextAreaField label={`${t.setup.bio} (${t.common.optional})`} name="bio" defaultValue={doctor?.bio ?? ""} errors={e.bio} />
    </>
  );
}

export function NewDoctorForm({ action, t, departments, accounts }: { action: Action; t: T; departments: DepartmentAdmin[]; accounts: PersonRef[] }) {
  const [state, formAction] = useActionState(action, initialFormState);
  const [choice, setChoice] = useState<"new" | "existing">("new");
  const e = state.fieldErrors ?? {};
  if (state.ok && state.data) {
    return (
      <div className="flex flex-col gap-4">
        <Alert tone="good">{t.setup.created}</Alert>
        {state.data.temporaryPassword && (
          <TemporaryPassword text={fill(t.staff.tempPasswordBody, { name: state.data.name })} password={state.data.temporaryPassword} />
        )}
        <a className="text-sm font-medium text-sky-700 hover:underline" href={`./${state.data.id}`}>
          {t.setup.schedule}
        </a>
      </div>
    );
  }

  return (
    <form action={formAction} className="flex max-w-2xl flex-col gap-4" noValidate>
      <FormMessage state={state} />
      <fieldset className="flex flex-col gap-2">
        <legend className="mb-1 text-sm font-medium">{t.setup.accountChoice}</legend>
        <label className="flex items-center gap-2 text-sm">
          <input type="radio" name="accountChoice" value="new" checked={choice === "new"} onChange={() => setChoice("new")} />
          {t.setup.newAccount}
        </label>
        {accounts.length > 0 && (
          <label className="flex items-center gap-2 text-sm">
            <input type="radio" name="accountChoice" value="existing" checked={choice === "existing"} onChange={() => setChoice("existing")} />
            {t.setup.existingAccount}
          </label>
        )}
      </fieldset>
      {choice === "new" ? (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label={t.staff.name} name="fullName" required errors={e["newAccount.fullName"] ?? e.fullName} />
          <Field label={t.login.phone} name="phone" type="tel" inputMode="tel" hint={t.login.phoneHint} required errors={e.phone} />
        </div>
      ) : (
        <SelectField label={t.setup.chooseAccount} name="userId" errors={e.userId} options={accounts.map((a) => ({ value: a.id, label: a.fullName }))} />
      )}
      {e.userId && choice === "new" && <Alert tone="bad">{e.userId.join(" ")}</Alert>}
      <ProfileFields t={t} state={state} departments={departments} />
      <div>
        <SubmitButton pendingText={t.common.saving}>{t.setup.addDoctor}</SubmitButton>
      </div>
    </form>
  );
}

export function DoctorProfileForm({ action, t, departments, doctor }: { action: Action; t: T; departments: DepartmentAdmin[]; doctor: DoctorAdmin }) {
  return (
    <ActionForm action={action} submitLabel={t.common.save} pendingLabel={t.common.saving} success={t.common.saved}>
      {(state) => (
        <>
          <ProfileFields t={t} state={state} departments={departments} doctor={doctor} />
          <label className="flex items-center gap-2 text-sm">
            <input type="checkbox" name="isAcceptingBookings" defaultChecked={doctor.isAcceptingBookings} />
            {t.setup.acceptingLabel}
          </label>
        </>
      )}
    </ActionForm>
  );
}

export function ScheduleForm({ action, t, schedule }: { action: Action; t: T; schedule: TimeRange[] }) {
  return (
    <ActionForm action={action} submitLabel={t.setup.saveSchedule} pendingLabel={t.common.saving} success={t.setup.scheduleSaved}>
      {(state) => (
        <>
          <p className="text-sm text-zinc-500">{t.setup.scheduleHint}</p>
          <ListErrors state={state} field="sessions" />
          <HoursEditor name="sessions" initial={schedule} t={t} label={t.setup.schedule} />
        </>
      )}
    </ActionForm>
  );
}

export function TimeOffForm({ action, t, submitLabel }: { action: Action; t: T; submitLabel: string }) {
  return (
    <ActionForm action={action} submitLabel={submitLabel} pendingLabel={t.common.saving} success={t.common.saved}>
      {(state) => {
        const e = state.fieldErrors ?? {};
        return (
          <>
            <div className="grid gap-4 sm:grid-cols-2">
              <Field label={t.setup.startDate} name="startDate" type="date" required errors={e.startDate} />
              <Field label={t.setup.endDate} name="endDate" type="date" required errors={e.endDate} />
              <Field label={t.setup.startTime} name="startTime" type="time" errors={e.startTime} />
              <Field label={t.setup.endTime} name="endTime" type="time" errors={e.endTime} />
            </div>
            <p className="text-xs text-zinc-500">{t.setup.timeHint}</p>
            <Field label={`${t.setup.reason} (${t.common.optional})`} name="reason" errors={e.reason} />
          </>
        );
      }}
    </ActionForm>
  );
}

/** A small button form (approve, decline, cancel) with an optional note. */
export function DecisionButton({ action, label, withNote, noteLabel, t, variant = "secondary", confirm }: {
  action: Action; label: string; withNote?: boolean; noteLabel?: string; t: T; variant?: "primary" | "secondary" | "danger"; confirm?: string;
}) {
  // Several of these sit on one page (one per row), so each note box needs its own id for its label.
  const noteId = useId();
  return (
    <ActionForm action={action} submitLabel={label} variant={variant} confirmMessage={confirm} className="flex flex-wrap items-end gap-2">
      {() => (withNote ? <Field id={noteId} label={noteLabel ?? `${t.setup.note} (${t.common.optional})`} name="note" required={noteLabel !== undefined} /> : null)}
    </ActionForm>
  );
}
