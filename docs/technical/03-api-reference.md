# 3. API reference

Every HTTP endpoint the API offers, as of Stage 0. In Development the same
information is browsable at `http://localhost:5080/scalar` and machine-readable
at `http://localhost:5080/openapi/v1.json`.

## 3.1 Conventions (apply to every endpoint)

| Topic | Rule |
| --- | --- |
| Base path | Business endpoints live under `/api/v1/`. A breaking change gets `/api/v2/` while `v1` keeps working. Health endpoints are outside the versioned path. |
| Format | JSON, UTF-8. Property names in `camelCase`. |
| Times | ISO 8601 with offset, always UTC (`2026-12-20T18:52:09.10+00:00`). Screens convert to the hospital's time zone. |
| Ids | Version 7 GUIDs as strings (`0193f4b2-...`). |
| Errors | Problem details (RFC 9457), content type `application/problem+json`, with `type`, `title`, `status`, `traceId`, and for validation errors an `errors` object. |
| Authentication | None in Stage 0. From Stage 2: a secure session cookie set by the login endpoint; every endpoint states which roles may call it. |
| Hospital scope | From Stage 1, hospital endpoints act only inside the hospital resolved from the request; there is no way to name another hospital. |
| From the browser | Call through the web app's origin (`/api/...`), which forwards to the API. |

Status codes used:

| Code | Meaning in HMS |
| --- | --- |
| `200 OK` | Success with a body |
| `201 Created` | A record was created (later stages) |
| `204 No Content` | Success without a body (later stages) |
| `400 Bad Request` | Validation failed; see `errors` (later stages) |
| `401 Unauthorized` | Not logged in (Stage 2+) |
| `403 Forbidden` | Logged in but not allowed (Stage 2+) |
| `404 Not Found` | No such route or record |
| `409 Conflict` | The change clashes with current data, for example a slot just taken (Stage 4+) |
| `500 Internal Server Error` | Unexpected failure; details only in server logs |
| `503 Service Unavailable` | Readiness failed (a dependency is down) |

## 3.2 Endpoint summary

| Method | Path | Purpose | Auth |
| --- | --- | --- | --- |
| `GET` | `/health/live` | Is the API process up? | Public |
| `GET` | `/health/ready` | Can the API serve requests (database reachable)? | Public |
| `GET` | `/api/v1/system/info` | Product name, build version, server time | Public |
| `GET` | `/openapi/v1.json` | OpenAPI 3 description of the API | Development only |
| `GET` | `/scalar` | Browsable API reference | Development only |

## 3.3 Health

### `GET /health/live`

Liveness probe. Runs no dependency checks, so it answers `200` whenever the
process can handle a request. Container platforms use it to decide whether to
restart the API.

**Response `200`**

```json
{ "status": "Healthy", "totalDurationMs": 0.4, "checks": [] }
```

### `GET /health/ready`

Readiness probe. Runs every check tagged `ready`; today that is `database`
(a trivial query through EF Core). Load balancers use it to decide whether to
send traffic.

**Response `200`** (all checks pass)

```json
{
  "status": "Healthy",
  "totalDurationMs": 41.8,
  "checks": [ { "name": "database", "status": "Healthy", "durationMs": 36.0 } ]
}
```

**Response `503`** (a check fails): same shape, with `"status": "Unhealthy"` on
the failing check and overall. No error text is included.

| Field | Type | Meaning |
| --- | --- | --- |
| `status` | string | `Healthy`, `Degraded` or `Unhealthy` overall |
| `totalDurationMs` | number | Time to run all checks, milliseconds |
| `checks[].name` | string | Check name (`database`) |
| `checks[].status` | string | That check's result |
| `checks[].durationMs` | number | That check's time, milliseconds |

```bash
curl -i http://localhost:5080/health/ready
```

## 3.4 System

### `GET /api/v1/system/info`

Operation id `GetSystemInfo`, tag `System`. Returns which build is running. The
home screen uses it to show "Connected" and the version.

**Response `200`**

```json
{
  "name": "HMS",
  "version": "0.1.0+65b194a...",
  "serverTimeUtc": "2026-12-20T18:52:09.1036289+00:00"
}
```

| Field | Type | Meaning |
| --- | --- | --- |
| `name` | string | Product name |
| `version` | string | Semantic version, plus `+<git commit>` when built from a git checkout |
| `serverTimeUtc` | string (date-time) | The server's clock, UTC. Useful for spotting clock drift. |

```bash
curl http://localhost:5080/api/v1/system/info
# or through the web app:
curl http://localhost:3000/api/v1/system/info
```

## 3.5 Errors: example

Any unknown route:

```bash
curl -i http://localhost:5080/api/v1/does-not-exist
```

```http
HTTP/1.1 404 Not Found
Content-Type: application/problem+json

{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.5","title":"Not Found","status":404,"traceId":"00-2d85...-00"}
```

## 3.6 Planned endpoints

Listed so reviewers can see where each stage will add to the API. Each is
documented here in full when it lands.

| Stage | Area | Examples |
| --- | --- | --- |
| 1 | Platform | `GET/POST /api/v1/platform/hospitals`, pause and remove a hospital |
| 2 | Accounts | `POST /api/v1/auth/register`, `/login`, `/logout`, `/password-reset`; `GET /api/v1/me` |
| 3 | Hospital setup | departments, doctors, schedules, time off, fees |
| 4 | Booking | doctor search, free slots, book, cancel, reschedule |
| 5 | Clinic day | check-in, queue, start and finish visit, walk-ins, no-shows |
| 6 | Visit record | vitals, notes, diagnosis, prescription, follow-up |
| 8 | Reports | manager, management and platform dashboards |
