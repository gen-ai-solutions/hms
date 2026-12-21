"use client";

import { useState } from "react";
import { Button } from "@/components/ui";
import type { Messages } from "@/i18n";
import { WEEKDAYS, type TimeRange, type Weekday } from "@/lib/api/types";
import { shortTime } from "@/lib/hours";

type T = Pick<Messages, "hours" | "weekdays">;

/**
 * Edits a list of weekly periods (day, from, to). The list travels to the server action
 * as JSON in one hidden field named `name`; the API checks overlaps and order.
 */
export function HoursEditor({ name, initial, t, label }: { name: string; initial: TimeRange[] | null; t: T; label: string }) {
  const [rows, setRows] = useState<TimeRange[]>(
    (initial ?? []).map((r) => ({ day: r.day, start: shortTime(r.start), end: shortTime(r.end) })),
  );
  const update = (i: number, patch: Partial<TimeRange>) => setRows((old) => old.map((r, j) => (j === i ? { ...r, ...patch } : r)));

  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="mb-1 text-sm font-medium">{label}</legend>
      <input type="hidden" name={name} value={JSON.stringify(rows)} />
      {rows.length === 0 && <p className="text-sm text-zinc-500">{t.hours.none}</p>}
      {rows.map((row, i) => (
        <div key={i} className="flex flex-wrap items-end gap-2" data-testid="hours-row">
          <label className="flex flex-col gap-1 text-xs">
            {t.hours.day}
            <select
              value={row.day}
              onChange={(e) => update(i, { day: e.target.value as Weekday })}
              className="rounded-lg border border-zinc-300 bg-white px-2 py-1.5 text-sm dark:border-zinc-700 dark:bg-zinc-950"
            >
              {WEEKDAYS.map((d) => (
                <option key={d} value={d}>
                  {t.weekdays[d]}
                </option>
              ))}
            </select>
          </label>
          <label className="flex flex-col gap-1 text-xs">
            {t.hours.from}
            <input
              type="time"
              value={row.start}
              onChange={(e) => update(i, { start: e.target.value })}
              className="rounded-lg border border-zinc-300 bg-white px-2 py-1 text-sm dark:border-zinc-700 dark:bg-zinc-950"
            />
          </label>
          <label className="flex flex-col gap-1 text-xs">
            {t.hours.to}
            <input
              type="time"
              value={row.end}
              onChange={(e) => update(i, { end: e.target.value })}
              className="rounded-lg border border-zinc-300 bg-white px-2 py-1 text-sm dark:border-zinc-700 dark:bg-zinc-950"
            />
          </label>
          <Button type="button" variant="ghost" onClick={() => setRows((old) => old.filter((_, j) => j !== i))}>
            {t.hours.remove}
          </Button>
        </div>
      ))}
      <div>
        <Button
          type="button"
          variant="secondary"
          onClick={() => {
            // A new row copies the last one's times on the next day: quick to fill a week.
            const last = rows.at(-1);
            const next = last ? WEEKDAYS[(WEEKDAYS.indexOf(last.day) + 1) % 7] : "Monday";
            setRows((old) => [...old, { day: next, start: last?.start ?? "09:00", end: last?.end ?? "13:00" }]);
          }}
        >
          {t.hours.add}
        </Button>
      </div>
    </fieldset>
  );
}

/** Read-only weekly hours: one line per day. */
export function WeeklyHoursView({ ranges, t, emptyText }: { ranges: TimeRange[] | null; t: T; emptyText?: string }) {
  if (!ranges || ranges.length === 0) return <p className="text-sm text-zinc-500">{emptyText ?? t.hours.none}</p>;
  const byDay = new Map<Weekday, string[]>();
  for (const r of ranges) byDay.set(r.day, [...(byDay.get(r.day) ?? []), `${shortTime(r.start)}–${shortTime(r.end)}`]);
  return (
    <dl className="grid grid-cols-[max-content_1fr] gap-x-4 gap-y-1 text-sm">
      {WEEKDAYS.map((d) => (
        <div key={d} className="contents">
          <dt className="text-zinc-500">{t.weekdays[d]}</dt>
          <dd dir="ltr" className="text-start">{byDay.get(d)?.join(", ") ?? t.hours.closed}</dd>
        </div>
      ))}
    </dl>
  );
}
