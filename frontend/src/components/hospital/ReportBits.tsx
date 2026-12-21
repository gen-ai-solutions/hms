import type { ReactNode } from "react";
import { cx } from "@/components/ui";

/** A headline number with a short line under it. */
export function Stat({ label, value, note, tone }: { label: string; value: ReactNode; note?: ReactNode; tone?: "warn" }) {
  return (
    <div
      className={cx(
        "rounded-xl border bg-white p-4 shadow-sm dark:bg-zinc-900",
        tone === "warn" ? "border-amber-300 dark:border-amber-800" : "border-zinc-200 dark:border-zinc-800",
      )}
      data-testid="stat"
    >
      <p className="text-xs font-medium text-zinc-500">{label}</p>
      <p className="mt-1 text-2xl font-semibold tabular-nums">{value}</p>
      {note && <p className="mt-1 text-xs text-zinc-500">{note}</p>}
    </div>
  );
}

/**
 * A plain bar for a count, scaled to the largest in its list. Text beside it carries the
 * number, so the bar is decoration for sighted readers and hidden from screen readers.
 */
export function Bar({ value, max, tone = "info" }: { value: number; max: number; tone?: "info" | "warn" }) {
  const width = max <= 0 ? 0 : Math.max(2, Math.round((value / max) * 100));
  return (
    <div className="h-2 w-full min-w-16 rounded-full bg-zinc-100 dark:bg-zinc-800" aria-hidden="true">
      <div
        className={cx("h-2 rounded-full", tone === "warn" ? "bg-amber-500" : "bg-sky-500")}
        style={{ width: `${value > 0 ? width : 0}%` }}
      />
    </div>
  );
}
