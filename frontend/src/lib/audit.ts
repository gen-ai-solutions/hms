/**
 * Turns an audit entry's details, {"field": {"before": x, "after": y}}, into short
 * readable lines such as "fullName: Ali → Ali Raza". Encrypted fields only say "changed".
 */
export function describeAuditDetails(details: unknown): string[] {
  if (!details || typeof details !== "object" || Array.isArray(details)) return [];
  const show = (v: unknown) => (v === null || v === undefined ? "—" : typeof v === "object" ? JSON.stringify(v) : String(v));
  return Object.entries(details as Record<string, unknown>).map(([field, change]) => {
    if (change && typeof change === "object" && !Array.isArray(change)) {
      const c = change as { before?: unknown; after?: unknown; changed?: boolean };
      if (c.changed === true) return `${field}: changed`;
      if ("before" in c && "after" in c) return `${field}: ${show(c.before)} → ${show(c.after)}`;
      if ("after" in c) return `${field}: ${show(c.after)}`;
      if ("before" in c) return `${field}: ${show(c.before)} (removed)`;
    }
    return `${field}: ${show(change)}`;
  });
}
