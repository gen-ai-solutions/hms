# ADR-0020: Hospital addresses: one path segment, mapped from subdomains later

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 1

## Context

The plan's default is that each hospital gets its own subdomain
(`city-hospital.<platform address>`). Subdomains need a wildcard DNS record and
a wildcard certificate, which only exist once hosting is chosen (Stage 9).
Developers and tests run on `localhost`, which has no subdomains.

## Options considered

1. **Subdomains only:** matches the plan's final shape, but cannot run locally
   or in CI without DNS tricks.
2. **A path segment** (`/city-hospital/...` in the web app,
   `/api/v1/h/city-hospital/...` in the API), with subdomains mapped onto it later.
3. **A header** chosen by the web app: invisible in URLs, harder to test and to
   link to.

## Decision

Option 2. The hospital's address name (slug) is the first path segment of the
web app and appears after `/h/` in the API. At go-live, a small rule in the web
app (or the hosting proxy) will map `city-hospital.<domain>/x` to `/city-hospital/x`,
so both forms work.

## Why

- Every environment, from a laptop to CI, works the same way.
- The hospital is explicit in every API call, so tests and logs show which
  hospital a request was for.
- The session cookie can be scoped to the hospital's path, so it is never sent
  to another hospital's pages.

## Consequences

- Slugs that clash with app routes are reserved (`platform`, `api`, `admin`, ...).
- A slug cannot change after creation, because links, bookmarks and reminder
  emails contain it.
