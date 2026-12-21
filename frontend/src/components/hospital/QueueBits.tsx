import type { ReactNode } from "react";
import { fill, type Messages } from "@/i18n";
import type { Appointment, DoctorDay } from "@/lib/api/types";
import { minutesSince } from "@/lib/format";

type T = Pick<Messages, "clinic" | "booking">;

/** One waiting patient: token, name and how long they have waited. */
export function QueueLine({ a, t, action }: { a: Appointment; t: T; action?: ReactNode }) {
  return (
    <li className="flex flex-wrap items-center justify-between gap-2 py-2" data-testid="queue-line">
      <div className="flex items-center gap-3">
        <span className="min-w-14 rounded-md bg-sky-100 px-2 py-1 text-center text-sm font-semibold text-sky-900 dark:bg-sky-950 dark:text-sky-100">
          {a.tokenNumber}
        </span>
        <div className="text-sm">
          <p className="font-medium">{a.patient.fullName}</p>
          <p className="text-xs text-zinc-500">
            {a.patient.medicalRecordNumber}
            {a.source === "WalkIn" ? ` · ${t.booking.status_CheckedIn}` : ` · ${a.localTime}`}
            {a.checkedInAt && ` · ${fill(t.clinic.waitingSince, { minutes: minutesSince(a.checkedInAt) })}`}
          </p>
          {a.reason && <p className="text-xs text-zinc-500">{a.reason}</p>}
        </div>
      </div>
      {action}
    </li>
  );
}

/** "Now seeing" with the patient's token and name, or "Nobody". */
export function NowSeeing({ day, t, action }: { day: DoctorDay; t: T; action?: ReactNode }) {
  const a = day.nowSeeing;
  return (
    <div className="flex flex-wrap items-center justify-between gap-3 rounded-lg bg-emerald-50 p-4 dark:bg-emerald-950" data-testid="now-seeing">
      <div>
        <p className="text-xs uppercase tracking-wide text-emerald-800 dark:text-emerald-200">{t.clinic.nowSeeing}</p>
        {a ? (
          <p className="text-lg font-semibold">
            {fill(t.clinic.token, { number: a.tokenNumber ?? "" })} · {a.patient.fullName}
          </p>
        ) : (
          <p className="text-lg font-semibold">{t.clinic.nobody}</p>
        )}
      </div>
      {action}
    </div>
  );
}
