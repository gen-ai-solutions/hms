/** Helpers for reading HTML form fields in server actions. */

/** Trimmed text, or null when empty. */
export function text(form: FormData, name: string): string | null {
  const value = form.get(name);
  if (typeof value !== "string") return null;
  const trimmed = value.trim();
  return trimmed === "" ? null : trimmed;
}

/** Text exactly as typed (passwords must not be trimmed). */
export function raw(form: FormData, name: string): string {
  const value = form.get(name);
  return typeof value === "string" ? value : "";
}

/** A whole number, or null when empty or not a number. */
export function int(form: FormData, name: string): number | null {
  const value = text(form, name);
  if (value === null) return null;
  const n = Number(value);
  return Number.isInteger(n) ? n : null;
}

export function bool(form: FormData, name: string): boolean {
  const value = form.get(name);
  return value === "on" || value === "true";
}
