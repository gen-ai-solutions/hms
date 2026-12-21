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

/** Shows an E.164 Pakistani mobile the way people write it: 0300 1234567. */
export function formatPhone(e164: string | null | undefined): string {
  if (!e164) return "—";
  const pk = /^\+92(3\d{2})(\d{7})$/.exec(e164);
  return pk ? `0${pk[1]} ${pk[2]}` : e164;
}
