import { Badge } from "@/components/ui";
import type { Messages } from "@/i18n";
import type { Appointment } from "@/lib/api/types";
import { formatDate, formatMoney } from "@/lib/format";

type T = Pick<Messages, "booking">;

const statusTone = {
  Booked: "info",
  CheckedIn: "warn",
  InConsultation: "warn",
  Completed: "good",
  Cancelled: "neutral",
  NoShow: "bad",
} as const;

export function AppointmentStatusBadge({ a, t }: { a: Appointment; t: T }) {
  return <Badge tone={statusTone[a.status]}>{t.booking[`status_${a.status}`]}</Badge>;
}

/** "Mon 4 Jan 2027, 09:30": the appointment's local day and time. */
export function AppointmentWhen({ a }: { a: Appointment }) {
  const weekday = new Intl.DateTimeFormat("en-GB", { weekday: "short", timeZone: "UTC" }).format(new Date(`${a.localDate}T12:00:00Z`));
  return (
    <span>
      {weekday} {formatDate(`${a.localDate}T12:00:00Z`, "UTC")}, <span dir="ltr">{a.localTime}</span>
    </span>
  );
}

export function FeeBadge({ a, t }: { a: Appointment; t: T }) {
  const tone = a.feeStatus === "Unpaid" ? "warn" : "good";
  return (
    <Badge tone={tone}>
      {t.booking[`fee_${a.feeStatus}`]}
      {a.feeStatus !== "Waived" && ` · ${formatMoney(a.fee)}`}
    </Badge>
  );
}
