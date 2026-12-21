"use client";

import type { Messages } from "@/i18n";
import type { DoctorSlots } from "@/lib/api/types";
import { formatDate } from "@/lib/format";

type T = Pick<Messages, "booking">;

/** Free slots as radio buttons, one group per day. The chosen slot posts as `startsAt`. */
export function SlotPicker({ slots, t, errors }: { slots: DoctorSlots; t: T; errors?: string[] }) {
  return (
    <fieldset className="flex flex-col gap-4">
      <legend className="mb-1 text-sm font-medium">{t.booking.chooseTime}</legend>
      {errors?.length ? <p className="text-sm text-red-600">{errors.join(" ")}</p> : null}
      {slots.days.map((day) => (
        <div key={day.date}>
          <p className="mb-2 text-sm font-semibold">
            {new Intl.DateTimeFormat("en-GB", { weekday: "long", timeZone: "UTC" }).format(new Date(`${day.date}T12:00:00Z`))},{" "}
            {formatDate(`${day.date}T12:00:00Z`, "UTC")}
          </p>
          {day.slots.length === 0 ? (
            <p className="text-sm text-zinc-500">{t.booking.noSlots}</p>
          ) : (
            <div className="flex flex-wrap gap-2">
              {day.slots.map((slot) => (
                <label
                  key={slot.startsAt}
                  className="cursor-pointer rounded-lg border border-zinc-300 px-3 py-1.5 text-sm has-[:checked]:border-sky-700 has-[:checked]:bg-sky-700 has-[:checked]:text-white dark:border-zinc-700"
                >
                  <input type="radio" name="startsAt" value={slot.startsAt} className="sr-only" required />
                  <span dir="ltr">{slot.localTime}</span>
                </label>
              ))}
            </div>
          )}
        </div>
      ))}
    </fieldset>
  );
}
