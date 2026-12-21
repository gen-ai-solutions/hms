# ADR-0019: Turn off Next.js Cache Components

- **Status:** Accepted (replaces the Cache Components part of ADR-0011)
- **Date:** 2026-12-21
- **Stage:** 1

## Context

ADR-0011 turned on Cache Components and partial prerendering. From Stage 1,
almost every screen depends on who is signed in. Under Cache Components,
reading the session cookie outside a `<Suspense>` boundary is a build error, so
every authenticated layout and page would need extra boundaries or opt-outs.

## Options considered

1. **Keep Cache Components**, wrapping each session read in `<Suspense>` and
   using `"use cache: private"`.
2. **Turn it off.** Pages that read cookies render per request; `fetch` is still
   uncached by default in Next.js 16.

## Decision

Option 2: `cacheComponents` and `partialPrefetching` are removed from
`next.config.ts`. Only the public home page still streams its status card in a
`<Suspense>` boundary.

## Why

- Nearly every page is per user and per request, so a prerendered shell would
  hold little.
- Fewer moving parts means less risk of caching one patient's data and showing it
  to another, which matters more than speed here.
- Nothing is cached unless code asks for it, the property ADR-0011 wanted, still holds.

## Consequences

- Public pages (hospital landing pages) can opt into caching later if traffic
  needs it.
