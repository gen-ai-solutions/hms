/**
 * Date and number formatting. Times come from the API in UTC and are always shown in
 * the hospital's time zone, never the device's, so staff in one hospital see the same
 * clock whatever their phone's setting.
 */

export const DEFAULT_TIME_ZONE = "Asia/Karachi";

export function formatDateTime(iso: string | null | undefined, timeZone = DEFAULT_TIME_ZONE): string {
  if (!iso) return "—";
  return new Intl.DateTimeFormat("en-GB", {
    timeZone,
    day: "numeric",
    month: "short",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
    hour12: true,
  }).format(new Date(iso));
}

export function formatDate(iso: string | null | undefined, timeZone = DEFAULT_TIME_ZONE): string {
  if (!iso) return "—";
  return new Intl.DateTimeFormat("en-GB", { timeZone, day: "numeric", month: "short", year: "numeric" }).format(
    new Date(iso),
  );
}

export function formatTime(iso: string | null | undefined, timeZone = DEFAULT_TIME_ZONE): string {
  if (!iso) return "—";
  return new Intl.DateTimeFormat("en-GB", { timeZone, hour: "2-digit", minute: "2-digit", hour12: true }).format(
    new Date(iso),
  );
}

/** Pakistani rupees, no decimals (fees are whole rupees). */
export function formatMoney(amount: number | null | undefined, currency = "PKR"): string {
  if (amount === null || amount === undefined) return "—";
  return new Intl.NumberFormat("en-PK", { style: "currency", currency, maximumFractionDigits: 0 }).format(amount);
}

/** A 0 to 1 rate as a whole percentage ("12%"); a dash when there is nothing to divide by. */
export function formatPercent(rate: number | null | undefined): string {
  if (rate === null || rate === undefined) return "—";
  return `${Math.round(rate * 100)}%`;
}

/** Shows an E.164 Pakistani mobile the way people write it: 0300 1234567. */
export function formatPhone(e164: string | null | undefined): string {
  if (!e164) return "—";
  const pk = /^\+92(3\d{2})(\d{7})$/.exec(e164);
  return pk ? `0${pk[1]} ${pk[2]}` : e164;
}

/** The UTC offset of a time zone on a given day, as "+05:00" (taken at noon to avoid DST edges). */
export function offsetOn(day: string, timeZone = DEFAULT_TIME_ZONE): string {
  const noon = new Date(`${day}T12:00:00Z`);
  const name = new Intl.DateTimeFormat("en-US", { timeZone, timeZoneName: "longOffset" })
    .formatToParts(noon)
    .find((p) => p.type === "timeZoneName")?.value;
  const match = name?.match(/GMT([+-]\d{2}:\d{2})/);
  return match ? match[1] : "+00:00";
}

/** Start of a calendar day in a hospital's zone, as an ISO instant the API understands. */
export function startOfDay(day: string, timeZone = DEFAULT_TIME_ZONE): string {
  return `${day}T00:00:00${offsetOn(day, timeZone)}`;
}

/** Start of the next day: use as an exclusive "to" so the whole day is included. */
export function startOfNextDay(day: string, timeZone = DEFAULT_TIME_ZONE): string {
  const next = new Date(`${day}T12:00:00Z`);
  next.setUTCDate(next.getUTCDate() + 1);
  return startOfDay(next.toISOString().slice(0, 10), timeZone);
}

/** Today's date (YYYY-MM-DD) in a time zone, for comparing with an appointment's local day. */
export function localToday(timeZone = DEFAULT_TIME_ZONE, now = new Date()): string {
  // en-CA formats dates as YYYY-MM-DD.
  return new Intl.DateTimeFormat("en-CA", { timeZone, year: "numeric", month: "2-digit", day: "2-digit" }).format(now);
}

/** Whole minutes from an instant until now (never negative). */
export function minutesSince(iso: string, now = Date.now()): number {
  return Math.max(0, Math.floor((now - new Date(iso).getTime()) / 60000));
}

/** The time of this request, for server pages that compare appointment times with now. */
export function requestTime(): number {
  return Date.now();
}
