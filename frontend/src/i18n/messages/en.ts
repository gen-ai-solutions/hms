/**
 * English text for every screen. All visible words live in a messages file,
 * never inline in components, so adding Urdu means adding one file.
 * The Urdu file must have exactly the same shape (TypeScript enforces it).
 */
export const en = {
  app: {
    name: "HMS",
    tagline: "Digital hospital management",
    description:
      "One platform for hospitals to run appointments, clinic days and patient records. Features arrive stage by stage.",
  },
  status: {
    heading: "System status",
    checking: "Checking…",
    api: "API",
    database: "Database",
    version: "Version",
    online: "Connected",
    offline: "Not reachable",
    healthy: "Healthy",
    unhealthy: "Not healthy",
    unknown: "Unknown",
  },
  footer: {
    stage: "Stage 0: project setup",
  },
} as const;

/** The shape every language file must match. */
export type Messages = {
  [Section in keyof typeof en]: { [Key in keyof (typeof en)[Section]]: string };
};
