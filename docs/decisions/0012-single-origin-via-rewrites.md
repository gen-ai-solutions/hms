# ADR-0012: One origin for the browser, API calls forwarded by the web app

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

The browser loads screens from the web app and needs data from the API. If
these are on different addresses, the browser applies cross-origin rules, and
the login cookie (Stage 2) becomes a third-party cookie that browsers
increasingly block.

## Options considered

1. **Browser calls the API directly on its own address:** needs CORS
   configuration and cross-site cookies (`SameSite=None`), which are weaker and
   often blocked.
2. **A separate reverse proxy (for example nginx) in front of both:** works, but
   one more component to configure, deploy and secure.
3. **The web app forwards `/api/*` and `/health/*` to the API (Next.js
   rewrites).**

## Decision

Option 3. The browser only ever calls the web app's origin; `next.config.ts`
rewrites `/api/:path*` and `/health/:path*` to `API_BASE_URL`. Server-side code
in the web app calls the API directly.

## Why

- No CORS to configure or get wrong.
- The login cookie is first-party and can be `HttpOnly`, `Secure`,
  `SameSite=Strict`, the strongest settings.
- The API only needs to be reachable from the web app, not from the internet.
- No extra component to run.

## Consequences

- Rewrites are fixed when the web app is built, so the API address is a Docker
  build argument (`API_BASE_URL`), and changing it means rebuilding the image.
- If the hosting platform later puts its own proxy in front, the same paths
  (`/api`, `/health`) can be routed there instead, with no app changes.
