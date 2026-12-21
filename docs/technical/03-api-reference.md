# 3. API reference

Every HTTP endpoint the API offers, as of Stage 1. In Development the same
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
| Authentication | The `hms_session` cookie set by a login endpoint (see [chapter 9](09-tenancy-identity-and-sessions.md)). Every endpoint states who may call it. Failures: `401 not_authenticated`, `403 forbidden`, `403 password_change_required`. |
| Hospital scope | Hospital endpoints live under `/api/v1/h/{hospital}/` and act only inside that hospital. Unknown or removed hospital: `404 hospital_not_found`; paused: `403 hospital_paused`; a session from another hospital: `403 wrong_hospital` (ignored on public endpoints). |
| Codes | Every error body has a `code`. Generic ones: `validation_failed`, `not_found`, `duplicate`, `concurrent_update`, `bad_request`. Feature-specific codes are listed with each endpoint. |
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
| `POST` | `/api/v1/platform/auth/login` | Platform owner login | Public |
| `POST` | `/api/v1/platform/auth/logout` | End the session | Signed in |
| `GET` | `/api/v1/platform/auth/me` | The signed-in platform owner | Signed in |
| `POST` | `/api/v1/platform/auth/change-password` | Change password | Signed in |
| `GET` | `/api/v1/platform/hospitals` | List hospitals | Platform owner |
| `GET` | `/api/v1/platform/hospitals/{id}` | One hospital | Platform owner |
| `POST` | `/api/v1/platform/hospitals` | Add a hospital | Platform owner |
| `PUT` | `/api/v1/platform/hospitals/{id}` | Edit details | Platform owner |
| `PUT` | `/api/v1/platform/hospitals/{id}/plan` | Change plan and limits | Platform owner |
| `POST` | `/api/v1/platform/hospitals/{id}/pause` | Pause | Platform owner |
| `POST` | `/api/v1/platform/hospitals/{id}/resume` | Resume | Platform owner |
| `POST` | `/api/v1/platform/hospitals/{id}/remove` | Remove (final) | Platform owner |
| `GET` | `/api/v1/h/{hospital}` | Hospital's public profile | Public |
| `GET` | `/api/v1/h/{hospital}/departments` | Active departments | Public |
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

## 3.6 Platform: authentication

The same request and response shapes are used by hospital logins from Stage 2.

### `POST /api/v1/platform/auth/login`

```json
{ "phone": "0300 0000000", "password": "..." }
```

Any common spelling of the phone number works. On success: `200` with the
user (below) and a `Set-Cookie: hms_session=...; HttpOnly; SameSite=Strict`.

| Status | Code | When |
| --- | --- | --- |
| `401` | `invalid_credentials` | Unknown number or wrong password (one message for both) |
| `403` | `locked_out` | 5 wrong passwords; locked for 15 minutes |
| `403` | `account_disabled` | Right password, but the account is disabled |

### `GET /api/v1/platform/auth/me`

```json
{
  "id": "0193f4b2-...", "fullName": "Platform Owner", "phone": "+923000000000",
  "email": null, "role": "PlatformOwner", "hospital": null, "mustChangePassword": false
}
```

### `POST /api/v1/platform/auth/change-password`

```json
{ "currentPassword": "...", "newPassword": "..." }
```

`200` with the user; other sessions of this account end. `400 validation_failed`
with `errors.currentPassword` (wrong current password) or `errors.newPassword`
(too short, too common, contains the phone number, same as before).

### `POST /api/v1/platform/auth/logout`

`204`. The session is ended on the server, so a copied cookie stops working too.

## 3.7 Platform: hospitals

All need the platform owner. Hospital JSON:

```json
{
  "id": "0193f4b2-...", "name": "City Hospital", "slug": "city-hospital",
  "status": "Active", "plan": "Standard",
  "limits": { "maxDoctors": 50, "maxStaff": 120, "maxMonthlyAppointments": 20000 },
  "timeZoneId": "Asia/Karachi", "contactPhone": "+922134567890", "contactEmail": null,
  "address": null, "city": "Karachi",
  "createdAt": "2026-12-21T09:00:00+00:00", "updatedAt": "...", "pausedAt": null, "removedAt": null
}
```

`null` in a limit means no limit.

| Endpoint | Body | Result | Errors |
| --- | --- | --- | --- |
| `GET /platform/hospitals?search=&status=&page=&pageSize=` | | `200` page: `{ items, page, pageSize, totalCount, totalPages }`. Search covers name, slug and city, case-insensitive. Removed hospitals appear only with `status=Removed`. Page size 1 to 100, default 25. | |
| `GET /platform/hospitals/{id}` | | `200` hospital | `404` |
| `POST /platform/hospitals` | `{ name, slug, plan?, timeZoneId?, contactPhone?, contactEmail?, address?, city? }` | `201` hospital, `Location` header | `400` (field errors), `409 slug_taken` |
| `PUT /platform/hospitals/{id}` | `{ name, timeZoneId, contactPhone, contactEmail, address, city }` | `200` hospital | `400`, `404`, `422 hospital_removed`, `409 concurrent_update` |
| `PUT /platform/hospitals/{id}/plan` | `{ plan, limits: { maxDoctors, maxStaff, maxMonthlyAppointments } \| null }` (`null` = plan defaults) | `200` hospital | `400` limits below 1 or doctors above staff |
| `POST /platform/hospitals/{id}/pause` | | `200` hospital | `422 hospital_not_active` |
| `POST /platform/hospitals/{id}/resume` | | `200` hospital | `422 hospital_not_paused` |
| `POST /platform/hospitals/{id}/remove` | | `200` hospital | `422 hospital_removed` |

## 3.8 Hospital: public

Anyone may call these; a session from another hospital is ignored.

### `GET /api/v1/h/{hospital}`

```json
{ "name": "City Hospital", "slug": "city-hospital", "timeZoneId": "Asia/Karachi",
  "contactPhone": "+922134567890", "contactEmail": null, "address": null, "city": "Karachi" }
```

### `GET /api/v1/h/{hospital}/departments`

Active departments, sorted by name: `[ { "id": "...", "name": "Cardiology", "description": null } ]`.

## 3.9 Planned endpoints

Listed so reviewers can see where each stage will add to the API. Each is
documented here in full when it lands.

| Stage | Area | Examples |
| --- | --- | --- |
| 2 | Accounts | `POST /api/v1/auth/register`, `/login`, `/logout`, `/password-reset`; `GET /api/v1/me` |
| 3 | Hospital setup | departments, doctors, schedules, time off, fees |
| 4 | Booking | doctor search, free slots, book, cancel, reschedule |
| 5 | Clinic day | check-in, queue, start and finish visit, walk-ins, no-shows |
| 6 | Visit record | vitals, notes, diagnosis, prescription, follow-up |
| 8 | Reports | manager, management and platform dashboards |
