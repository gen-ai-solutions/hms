import { DecisionButton } from "@/components/hospital/SetupForms";
import { Badge, EmptyState } from "@/components/ui";
import type { Messages } from "@/i18n";
import type { FormState } from "@/lib/api/problem";
import type { TimeOff } from "@/lib/api/types";
import { formatDate, formatDateTime } from "@/lib/format";

type T = Pick<Messages, "setup" | "hours" | "weekdays" | "common" | "staff" | "login" | "hospitalAuth">;
type Act = (state: FormState, form: FormData) => Promise<FormState>;

const tone = { Requested: "warn", Approved: "good", Declined: "bad", Cancelled: "neutral" } as const;

/** Time off as a list, with the buttons each item allows. */
export function TimeOffList({
  t,
  items,
  timeZone,
  showDoctor,
  actions,
}: {
  t: T;
  items: TimeOff[];
  timeZone: string;
  showDoctor?: boolean;
  actions: (item: TimeOff) => { approve?: Act; decline?: Act; cancel?: Act };
}) {
  if (items.length === 0) return <EmptyState>{t.setup.noTimeOff}</EmptyState>;
  return (
    <ul className="flex flex-col divide-y divide-zinc-200 dark:divide-zinc-800">
      {items.map((item) => {
        const a = actions(item);
        const when = item.allDay
          ? item.startDate === item.endDate
            ? formatDate(`${item.startDate}T12:00:00Z`)
            : `${formatDate(`${item.startDate}T12:00:00Z`)} – ${formatDate(`${item.endDate}T12:00:00Z`)}`
          : `${formatDateTime(item.startsAt, timeZone)} – ${formatDateTime(item.endsAt, timeZone)}`;
        return (
          <li key={item.id} className="flex flex-col gap-2 py-3 sm:flex-row sm:items-start sm:justify-between" data-testid="time-off-item">
            <div className="text-sm">
              {showDoctor && <p className="font-medium">{item.doctorName}</p>}
              <p>
                {when} <Badge tone={tone[item.status]}>{t.setup[`status_${item.status}`]}</Badge>
              </p>
              {item.reason && <p className="text-zinc-500">{item.reason}</p>}
              {item.decisionNote && <p className="text-zinc-500">{item.decidedByName}: {item.decisionNote}</p>}
            </div>
            <div className="flex flex-wrap gap-2">
              {a.approve && <DecisionButton action={a.approve} label={t.setup.approve} t={t} variant="primary" />}
              {a.decline && <DecisionButton action={a.decline} label={t.setup.decline} t={t} withNote />}
              {a.cancel && <DecisionButton action={a.cancel} label={t.setup.cancelTimeOff} t={t} />}
            </div>
          </li>
        );
      })}
    </ul>
  );
}
