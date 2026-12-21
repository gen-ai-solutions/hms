# ADR-0049: Rate limits per client address, named only by trusted proxies

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 9

## Context

Lockout stops guessing one account's password, but not one address trying a few
passwords on many accounts, or asking for reset codes again and again (each one
can send a text that costs money). The browser never talks to the API directly: the
web app does, so the API sees the web app's address unless it is told otherwise,
and an `X-Forwarded-For` header can be written by anyone.

## Decision

- ASP.NET Core rate limiting with fixed windows per client address: logins, codes,
  sign-ups and resets 10 a minute; reset-code requests 5 per 15 minutes; all
  requests 1,200 a minute. `429` with `Retry-After` and `too_many_requests`.
- The API accepts `X-Forwarded-For` only from configured networks (private ones by
  default) and one hop.
- The web app passes on only the last `X-Forwarded-For` entry, and only with
  `TRUST_PROXY=true`, when a proxy in front of it sets the header.
- Traffic from the web app that names no client is not limited per address.

## Consequences

- Behind a proxy (any real hosting), each browser has its own allowance and cannot
  pick another address.
- Without a proxy, limits do not apply rather than one shared limit locking every
  patient and doctor out; lockout still protects each account. The checklist makes
  `TRUST_PROXY` part of go-live.
- The API must not be reachable from the internet directly, or a caller in a
  trusted network range could name any address.
