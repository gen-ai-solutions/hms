# ADR-0050: Strict security headers, with a content security policy on every page

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 9

## Context

Browsers can be told not to frame a site, not to guess content types, not to send
full addresses to other sites, and to load scripts only from the site itself.
Next.js puts small inline scripts in every page.

## Decision

- The API sends `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`,
  a `default-src 'none'` policy, `Cache-Control: no-store` on `/api`, and HSTS
  outside Development.
- The web app sends a content security policy that allows only this site for
  scripts, styles, images, fonts and connections (inline scripts and styles
  allowed; `unsafe-eval` only in development), refuses framing, plugins and forms
  to other sites, plus `nosniff`, `DENY`, a referrer policy, a permissions policy
  and HSTS in production.

## Consequences

- Clickjacking, content sniffing and scripts from other sites are blocked.
- Inline scripts are still allowed; moving to per-request nonces is later work and
  needs dynamic rendering of every page.
- The waiting-room screen cannot be embedded in another site; it is opened on its
  own (for example in a TV's browser).
