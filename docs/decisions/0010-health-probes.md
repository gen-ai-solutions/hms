# ADR-0010: Separate liveness and readiness health checks

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

Hosting platforms and load balancers ask an app whether it is healthy. The plan
sets "health check passes" as Stage 0's test. If one check covers everything, a
short database outage makes the platform restart every API instance, which
drops requests and does not fix the database.

## Options considered

1. **One `/health` endpoint including the database:** simple, but causes
   restart loops during database blips.
2. **One `/health` endpoint without the database:** never restarts wrongly, but
   sends traffic to instances that cannot serve it.
3. **Two probes:** liveness (process up, no dependencies) and readiness
   (dependencies reachable).

## Decision

`GET /health/live` runs no checks; `GET /health/ready` runs every check tagged
`ready` (today: the database). Both return a small JSON body with no error
details. Readiness returns `503` when a check fails.

## Why

- Matches how container platforms use probes: restart on failed liveness, hold
  traffic on failed readiness.
- New dependencies (email provider, background job storage) can be added as
  `ready` checks later without changing the endpoints.
- No error text in the body, because the endpoints are public.

## Consequences

- Hosting configuration (Stage 9) points the liveness probe at `/health/live`
  and the readiness probe at `/health/ready`.
- The web app's status card and the CI smoke test use readiness.
