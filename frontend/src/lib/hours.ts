import type { TimeRange, Weekday } from "@/lib/api/types";

/** "09:00:00" → "09:00". */
export function shortTime(time: string): string {
  return time.slice(0, 5);
}

/** Groups periods by day for display: { Monday: ["09:00–13:00", "17:00–21:00"] }. */
export function groupByDay(ranges: TimeRange[] | null | undefined): Partial<Record<Weekday, string[]>> {
  const out: Partial<Record<Weekday, string[]>> = {};
  for (const r of ranges ?? []) {
    (out[r.day] ??= []).push(`${shortTime(r.start)}–${shortTime(r.end)}`);
  }
  return out;
}

/** Reads the hours editor's hidden JSON field. Bad or missing JSON means "no periods". */
export function parseHours(value: FormDataEntryValue | null): TimeRange[] {
  if (typeof value !== "string" || value.trim() === "") return [];
  try {
    const parsed = JSON.parse(value) as unknown;
    if (!Array.isArray(parsed)) return [];
    return parsed
      .filter((r): r is TimeRange => typeof r === "object" && r !== null && "day" in r && "start" in r && "end" in r)
      .map((r) => ({ day: r.day, start: normaliseTime(r.start), end: normaliseTime(r.end) }));
  } catch {
    return [];
  }
}

/** "9:00" or "09:00" → "09:00". Leaves anything else for the API to reject. */
export function normaliseTime(value: string): string {
  const m = /^(\d{1,2}):(\d{2})(?::\d{2})?$/.exec(value.trim());
  return m ? `${m[1].padStart(2, "0")}:${m[2]}` : value;
}
