# 3. API reference

Every HTTP endpoint the API offers, as of Stage 3. In Development the same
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
| `201 Created` | A record was created |
| `204 No Content` | Success without a body |
| `400 Bad Request` | Validation failed; see `errors` |
| `401 Unauthorized` | Not logged in |
| `403 Forbidden` | Logged in but not allowed |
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
| `GET` | `/api/v1/h/{hospital}/allergens` | The coded allergy list | Public |
| `POST` | `/api/v1/h/{hospital}/auth/register` | Patient sign-up (then signed in) | Public |
| `POST` | `/api/v1/h/{hospital}/auth/login` | Log in (patients and staff) | Public |
| `POST` | `/api/v1/h/{hospital}/auth/logout` | End the session | Signed in |
| `GET` | `/api/v1/h/{hospital}/auth/me` | The signed-in user | Signed in |
| `POST` | `/api/v1/h/{hospital}/auth/change-password` | Change password | Signed in |
| `POST` | `/api/v1/h/{hospital}/auth/forgot-password` | Send a reset code (always `202`) | Public |
| `POST` | `/api/v1/h/{hospital}/auth/reset-password` | New password with a code | Public |
| `GET` | `/api/v1/h/{hospital}/me/patients` | My record and family members | Patient |
| `POST` | `/api/v1/h/{hospital}/me/patients` | Add a family member | Patient |
| `GET` | `/api/v1/h/{hospital}/me/patients/{id}` | One of my records (logged as a view) | Patient |
| `PUT` | `/api/v1/h/{hospital}/me/patients/{id}` | Update a record | Patient |
| `GET` | `/api/v1/h/{hospital}/staff` | List staff (`role`, `active`, `search`, paging) | Management |
| `POST` | `/api/v1/h/{hospital}/staff` | Create a staff account (temporary password, once) | Management |
| `GET` | `/api/v1/h/{hospital}/staff/{id}` | One staff account | Management |
| `PUT` | `/api/v1/h/{hospital}/staff/{id}` | Edit name, role, email | Management |
| `POST` | `/api/v1/h/{hospital}/staff/{id}/disable` | Disable and log out | Management |
| `POST` | `/api/v1/h/{hospital}/staff/{id}/enable` | Enable | Management |
| `POST` | `/api/v1/h/{hospital}/staff/{id}/reset-password` | New temporary password, log out | Management |
| `GET` | `/api/v1/h/{hospital}/audit` | Search the audit log | Management |
| `GET` | `/api/v1/h/{hospital}/doctors` | Doctors taking bookings (`departmentId`, `search`) | Public |
| `GET` | `/api/v1/h/{hospital}/doctors/{id}` | One doctor's public profile and weekly schedule | Public |
| `GET` | `/api/v1/h/{hospital}/admin/settings` | Hospital settings | Staff |
| `PUT` | `/api/v1/h/{hospital}/admin/settings` | Change settings | Management |
| `GET` | `/api/v1/h/{hospital}/admin/holidays` | Holidays (`year`) | Staff |
| `POST` | `/api/v1/h/{hospital}/admin/holidays` | Add a holiday | Management |
| `DELETE` | `/api/v1/h/{hospital}/admin/holidays/{id}` | Remove a holiday | Management |
| `GET` | `/api/v1/h/{hospital}/admin/departments` (+ `/{id}`) | Departments with hours, managers, doctor count | Staff |
| `POST` | `/api/v1/h/{hospital}/admin/departments` | Add | Management |
| `PUT` | `/api/v1/h/{hospital}/admin/departments/{id}` | Edit name, description, hours | Management |
| `POST` | `/api/v1/h/{hospital}/admin/departments/{id}/deactivate`, `/activate` | Close, reopen | Management |
| `PUT` | `/api/v1/h/{hospital}/admin/departments/{id}/managers` | Assign managers | Management |
| `GET` | `/api/v1/h/{hospital}/admin/doctors` (+ `/{id}`) | Doctors (managers: own departments) | Management, manager |
| `GET` | `/api/v1/h/{hospital}/admin/doctors/unassigned-accounts` | Doctor accounts without a profile | Management |
| `POST` | `/api/v1/h/{hospital}/admin/doctors` | Add a doctor (existing or new account) | Management |
| `PUT` | `/api/v1/h/{hospital}/admin/doctors/{id}` | Edit profile | Management |
| `PUT` | `/api/v1/h/{hospital}/admin/doctors/{id}/schedule` | Replace weekly sessions | Management, manager of the department |
| `POST` | `/api/v1/h/{hospital}/admin/doctors/{id}/time-off` | Enter time off (approved) | Management, manager of the department |
| `GET` | `/api/v1/h/{hospital}/admin/time-off` | Time off (`status`, `doctorId`) | Management, manager |
| `POST` | `/api/v1/h/{hospital}/admin/time-off/{id}/approve`, `/decline`, `/cancel` | Decide | Management, manager of the department |
| `GET` | `/api/v1/h/{hospital}/me/doctor` | My doctor profile and schedule | Doctor |
| `GET` | `/api/v1/h/{hospital}/me/doctor/time-off` | My time off | Doctor |
| `POST` | `/api/v1/h/{hospital}/me/doctor/time-off` | Request time off | Doctor |
| `POST` | `/api/v1/h/{hospital}/me/doctor/time-off/{id}/cancel` | Cancel my time off | Doctor |
| `GET` | `/api/v1/h/{hospital}/booking-rules` | Cut-off, booking window, minimum notice, opening hours | Public |
| `GET` | `/api/v1/h/{hospital}/doctors/{id}/slots` | Free slots (`from`, `days` up to 14), online rules | Public |
| `GET` | `/api/v1/h/{hospital}/me/appointments` | My and my family's appointments (`scope=past` for past) | Patient |
| `POST` | `/api/v1/h/{hospital}/me/appointments` | Book | Patient |
| `POST` | `/api/v1/h/{hospital}/me/appointments/{id}/cancel`, `/reschedule` | Cancel, move (before the cut-off) | Patient |
| `GET` | `/api/v1/h/{hospital}/desk/appointments` | Day list (`date`, `doctorId`, `departmentId`, `status`) | Desk |
| `POST` | `/api/v1/h/{hospital}/desk/appointments` | Book for a patient | Desk |
| `POST` | `/api/v1/h/{hospital}/desk/appointments/{id}/cancel`, `/reschedule` | Cancel (reason required), move | Desk |
| `GET` | `/api/v1/h/{hospital}/desk/attention` | Booked appointments affected by time off, holidays or a doctor who stopped | Desk |
| `GET` | `/api/v1/h/{hospital}/desk/doctors/{id}/slots` | Free slots with desk rules | Desk |
| `GET` | `/api/v1/h/{hospital}/desk/patients` | Search (`search`: name, phone, MRN; at least 3 characters) | Desk |
| `POST` | `/api/v1/h/{hospital}/desk/patients` | Register a patient without an account | Desk |
| `GET`, `PUT` | `/api/v1/h/{hospital}/desk/patients/{id}` | Read (logged as a view), update | Desk |
| `GET` | `/api/v1/h/{hospital}/desk/patients/{id}/appointments` | The patient's appointments | Desk |
| `POST` | `/api/v1/h/{hospital}/desk/patients/{id}/online-access` | Create a login for a desk-registered record (temporary password) | Desk |
| `POST` | `/api/v1/h/{hospital}/desk/patients/{id}/reset-password` | New temporary password, in person | Desk |
| `GET` | `/api/v1/h/{hospital}/queue-board` | Waiting-room screen: tokens per doctor, no names (`departmentId`) | Public |
| `POST` | `/api/v1/h/{hospital}/desk/appointments/{id}/check-in` | Check in, next token; optional `payWith` | Desk |
| `POST` | `/api/v1/h/{hospital}/desk/appointments/{id}/undo-check-in` | Undo a mistaken check-in | Desk |
| `POST` | `/api/v1/h/{hospital}/desk/appointments/{id}/no-show` | Did not come (after the time has ended) | Desk |
| `POST` | `/api/v1/h/{hospital}/desk/no-shows` | Mark today's ended, booked appointments as no-shows | Desk |
| `POST` | `/api/v1/h/{hospital}/desk/appointments/{id}/payment`, `/waive-fee` | Record the fee paid, or waive it with a reason | Desk |
| `POST` | `/api/v1/h/{hospital}/desk/walk-ins` | Add a patient to a doctor's queue today | Desk |
| `GET` | `/api/v1/h/{hospital}/desk/queues` | Today's queues for every doctor (`departmentId`) | Desk |
| `GET` | `/api/v1/h/{hospital}/me/doctor/day` | My day (`date`) | Doctor |
| `POST` | `/api/v1/h/{hospital}/me/doctor/queue/next` | Call the lowest waiting token | Doctor |
| `POST` | `/api/v1/h/{hospital}/me/doctor/appointments/{id}/start`, `/complete` | Call out of turn; finish | Doctor |
| `GET`, `PUT` | `/api/v1/h/{hospital}/me/doctor/appointments/{id}/visit` | The visit workspace (logged as a view); save the draft | Doctor of the appointment |
| `POST` | `/api/v1/h/{hospital}/me/doctor/appointments/{id}/visit/sign`, `/visit/addenda` | Sign; add an addendum | Doctor of the appointment |
| `GET` | `/api/v1/h/{hospital}/me/doctor/patients/{id}/history` | Signed history (logged as a view) | Doctor the patient is booked with |
| `GET` | `/api/v1/h/{hospital}/me/doctor/unsigned` | Seen in the last 30 days, not yet signed | Doctor |
| `GET` | `/api/v1/h/{hospital}/me/visits` (+ `/{id}`) | My and my family's signed visit summaries | Patient |
| `GET` | `/api/v1/h/{hospital}/desk/follow-ups` | Follow-ups due (`from`, `to`), booked or not | Desk |
| `GET` | `/api/v1/h/{hospital}/admin/messages` | The message outbox (`status`, `patientId`, paging) | Management |
| `POST` | `/api/v1/h/{hospital}/admin/messages/{id}/retry` | Send a failed message again | Management |
| `GET` | `/api/v1/h/{hospital}/reports/overview` | Appointments, waits and fees for a period (`from`, `to`, `departmentId`) | Management, manager |
| `GET` | `/api/v1/h/{hospital}/reports/overview.csv` | The same as a CSV file (audited) | Management, manager |
| `GET` | `/api/v1/h/{hospital}/reports/today` | Today per doctor and the week ahead | Management, manager |
| `GET` | `/api/v1/platform/reports/overview` | Every hospital's usage against its plan | Platform owner |
| `POST` | `/api/v1/platform/auth/login/two-step`, `/api/v1/h/{hospital}/auth/login/two-step` | Finish a login with the authenticator code or a recovery code | Anyone |
| `GET`, `POST` | `…/auth/two-step`, `/setup`, `/enable`, `/disable`, `/recovery-codes` | Two-step login settings for the signed-in account | Signed in |
| `POST` | `/api/v1/h/{hospital}/staff/{id}/reset-two-step` | Turn off a colleague's two-step login (lost phone) | Management |
| `GET` | `/api/v1/platform/hospitals/{id}/management-accounts` | A hospital's management accounts | Platform owner |
| `POST` | `/api/v1/platform/hospitals/{id}/management-accounts` | Give a hospital a management account | Platform owner |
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

## 3.9 Hospital: accounts (Stage 2)

How these work is explained in [chapter 10](10-accounts-patients-and-audit.md).

### `POST /api/v1/h/{hospital}/auth/register`

```json
{ "fullName": "Ayesha Khan", "phone": "0300 1234567", "password": "a long sentence",
  "dateOfBirth": "1990-05-17", "sex": "Female", "email": null }
```

`201` with the same body as `auth/me`, and the session cookie. `sex` is `Female`,
`Male`, `Other` or `Unknown`. Errors: `400` (field errors on `fullName`, `phone`,
`password`, `dateOfBirth`, `sex`, `email`), `409 phone_registered`,
`403 hospital_paused`.

### `POST /api/v1/h/{hospital}/auth/login`

Same request and errors as the platform login (section 3.6), plus
`403 account_disabled`. Answers `invalid_credentials` for a number registered at
another hospital.

### `POST /api/v1/h/{hospital}/auth/forgot-password` and `/reset-password`

`forgot-password` takes `{ "phone": "..." }` and always answers `202`.
`reset-password` takes `{ "phone", "code", "newPassword" }` and answers `204`, or
`400` with an error on `code` (wrong, used, expired or burnt) or `newPassword`
(too weak; the code stays usable).

### `GET /api/v1/h/{hospital}/me/patients` and `/{id}`

```json
{ "id": "…", "medicalRecordNumber": "MRN-000001", "isAccountHolder": true,
  "fullName": "Ali Raza", "phone": "+923001234567", "email": null,
  "dateOfBirth": "1985-03-02", "age": 41, "sex": "Male", "bloodGroup": "BPositive",
  "allergies": [ { "code": "penicillins", "name": "Penicillins (e.g. amoxicillin)", "severity": "Severe", "description": null } ],
  "noKnownAllergies": false,
  "emergencyContact": { "name": "Sana Raza", "relationship": "Wife", "phone": "+923007654321" },
  "nationalIdMasked": "*****-****567-1", "receiveReminders": true }
```

Another account's record answers `404`.

### `POST /api/v1/h/{hospital}/me/patients`

`{ "fullName", "dateOfBirth", "sex", "phone" }` (phone optional: the account
holder's is used). `201`. `422 family_limit_reached` past 10 records.

### `PUT /api/v1/h/{hospital}/me/patients/{id}`

The whole profile: `fullName`, `phone`, `email`, `dateOfBirth`, `sex`,
`bloodGroup` (`APositive` … `ONegative` or null), `allergies` (list of
`{ code, severity, description }`), `noKnownAllergies`, `emergencyContact`
(`{ name, relationship, phone }` or null), `nationalId` (null keeps, `""` removes,
otherwise `42101-1234567-1` or 13 digits), `receiveReminders`. Field errors use
the request's names, for example `allergies[0]` or `emergencyContact.phone`.
`409 concurrent_update` if two saves collide.

### Staff: `/api/v1/h/{hospital}/staff`

Create takes `{ "fullName", "phone", "role", "email" }` with `role` one of
`Management`, `Manager`, `Doctor`, and answers `201`:

```json
{ "staff": { "id": "…", "fullName": "Dr Sara Ahmed", "phone": "+923451234567", "email": null,
             "role": "Doctor", "isActive": true, "mustChangePassword": true,
             "createdAt": "…", "lastLoginAt": null },
  "temporaryPassword": "tiger-4821-river" }
```

Errors: `409 phone_registered`, `422 staff_limit_reached`,
`422 cannot_disable_self`, `422 cannot_change_own_role`,
`422 last_management_account`, `422 use_change_password` (resetting your own).
A patient's id answers `404`.

### `GET /api/v1/h/{hospital}/audit`

Query: `from`, `to` (ISO instants, `to` exclusive), `userId`, `entityType`
(`User`, `Patient`), `entityId`, `action`, `page`, `pageSize`. Newest first.

```json
{ "items": [ { "id": 812, "occurredAt": "…", "userId": "…", "userName": "Mona Management",
               "userRole": "Management", "action": "RoleChanged", "entityType": "User",
               "entityId": "…", "details": { "role": { "before": "Doctor", "after": "Manager" } },
               "ipAddress": "10.0.0.4" } ],
  "page": 1, "pageSize": 25, "totalCount": 1, "totalPages": 1 }
```

Actions: `Create`, `Update`, `Delete`, `View`, `Login`, `LoginFailed`, `Logout`,
`PasswordChanged`, `PasswordReset`, `AccountDisabled`, `AccountEnabled`,
`RoleChanged`, `Export`.

### `POST /api/v1/platform/hospitals/{id}/management-accounts`

`{ "fullName", "phone", "email" }`, same answer as staff create.
`422 hospital_not_active` for a paused hospital, `422 staff_limit_reached`.

## 3.10 Hospital setup (Stage 3)

Explained in [chapter 11](11-hospital-setup.md).

Weekly hours travel as `[{ "day": "Monday", "start": "09:00", "end": "13:00" }]`
(answers use `"09:00:00"`). Errors on a list name the item, for example
`openingHours[1]` or `sessions[0]`.

### Settings

```json
{ "openingHours": [ { "day": "Monday", "start": "08:00:00", "end": "14:00:00" } ],
  "cancellationCutoffMinutes": 120, "bookingWindowDays": 30, "minimumNoticeMinutes": 60 }
```

`422 schedules_outside_hours` if a doctor's session would fall outside.

### Doctors

`POST /admin/doctors` takes either `userId` or
`newAccount: { fullName, phone, email }`, plus `departmentId`, `specialty`,
`qualifications`, `registrationNumber`, `consultationFee`, `slotMinutes`
(default 15) and `bio`. It answers `201` with `{ "doctor": {…}, "temporaryPassword": "…" | null }`.
Errors: `409 doctor_profile_exists`, `409 registration_exists`,
`409 phone_registered`, `422 doctor_limit_reached`, `422 staff_limit_reached`.

A doctor (admin view):

```json
{ "id": "…", "userId": "…", "fullName": "Dr Imran Qureshi", "phone": "+923451234567", "accountActive": true,
  "departmentId": "…", "departmentName": "Cardiology", "specialty": "Cardiology",
  "qualifications": "MBBS, FCPS", "registrationNumber": "12345-P", "consultationFee": 2500,
  "slotMinutes": 15, "isAcceptingBookings": true, "bio": null,
  "schedule": [ { "day": "Monday", "start": "09:00:00", "end": "12:00:00" } ] }
```

The public view leaves out the user id, phone, registration number and account state.

### Time off

Request: `{ "startDate": "2027-01-10", "endDate": "2027-01-12", "startTime": null, "endTime": null, "reason": "Conference" }`.
Answer:

```json
{ "id": "…", "doctorId": "…", "doctorName": "Dr Imran Qureshi",
  "startsAt": "2027-01-09T19:00:00+00:00", "endsAt": "2027-01-12T19:00:00+00:00",
  "startDate": "2027-01-10", "endDate": "2027-01-12", "allDay": true, "reason": "Conference",
  "status": "Requested", "requestedAt": "…", "decidedByName": null, "decidedAt": null, "decisionNote": null }
```

Errors: `400` on `endDate`, `endTime` or `startTime`; `409 time_off_overlaps`;
`422 time_off_already_decided`, `time_off_closed`, `time_off_past`;
`403 not_your_department`; `422 no_doctor_profile`.

## 3.11 Booking (Stage 4)

Explained in [chapter 12](12-booking.md). "Desk" means managers and management.

### Free slots

`GET /doctors/{id}/slots?from=2027-01-04&days=7` (public, online rules) and
`GET /desk/doctors/{id}/slots` (desk rules):

```json
{ "doctorId": "…", "doctorName": "Dr Ayesha Malik", "slotMinutes": 15, "fee": 2000,
  "days": [ { "date": "2027-01-04", "slots": [
    { "startsAt": "2027-01-04T04:00:00+00:00", "endsAt": "2027-01-04T04:15:00+00:00",
      "localDate": "2027-01-04", "localTime": "09:00" } ] } ] }
```

Every day in the range is listed, empty when there is nothing free. `422
doctor_not_bookable` if the doctor is not taking bookings.

### Booking

`POST /me/appointments` and `POST /desk/appointments` take
`{ "patientId": "…", "doctorId": "…", "startsAt": "2027-01-04T04:00:00+00:00", "reason": "Chest pain" }`
and answer `201` with an appointment:

```json
{ "id": "…", "patient": { "id": "…", "fullName": "Sana Khan", "medicalRecordNumber": "MRN-000001", "phone": "+923001234567" },
  "doctor": { "id": "…", "fullName": "Dr Ayesha Malik", "departmentName": "Cardiology" },
  "startsAt": "…", "endsAt": "…", "localDate": "2027-01-04", "localTime": "09:00",
  "status": "Booked", "source": "Online", "reason": "Chest pain", "fee": 2000, "feeStatus": "Unpaid",
  "patientCanChange": true, "cancellationReason": null, "rescheduleCount": 0 }
```

A patient may book only their own record or a family member's (`404` otherwise).
Errors: `422 slot_in_past`, `outside_booking_window`, `too_short_notice`,
`too_many_upcoming`, `monthly_limit_reached`, `doctor_not_bookable`;
`409 slot_not_available`, `slot_taken`, `patient_busy`, `already_booked_that_day`,
`concurrent_update`.

### Moving and cancelling

`POST …/{id}/reschedule` takes `{ "startsAt": "…" }`; `POST …/{id}/cancel` takes
`{ "reason": "…" }` (required at the desk). Extra errors: `422 too_late_to_change`
(patients after the cut-off), `cannot_reschedule`, `same_time`,
`invalid_status_change`; `400` on `reason` at the desk.

### Desk patients

`POST /desk/patients` takes `{ "fullName", "phone", "dateOfBirth", "sex", "email" }`
and answers `201` with the patient profile (which has `hasLogin`). `409
patient_exists` for the same name, phone and date of birth. `online-access` and
`reset-password` answer `{ "temporaryPassword": "…" }`; errors `409
patient_has_login`, `409 phone_registered`, `422 no_patient_account`.

### Needs attention

`GET /desk/attention` answers `[{ "appointment": {…}, "problem": "The doctor is on approved time off." }]`.

## 3.12 The clinic day (Stage 5)

Explained in [chapter 13](13-clinic-day.md). Appointments gain `tokenNumber`,
`checkedInAt`, `consultationStartedAt`, `completedAt`, `paymentMethod`
(`Cash`, `Card`, `BankTransfer`, `MobileWallet`), `receiptNumber`, `feeNote` and
`peopleAhead` (while checked in).

### Check-in and walk-ins

`POST /desk/appointments/{id}/check-in` takes `{ "payWith": "Cash" }` or `{}`.
`POST /desk/walk-ins` takes `{ "patientId", "doctorId", "reason", "payWith" }`
and answers `201`. Both answer an appointment with its token. Errors:
`422 not_today`, `invalid_status_change`, `hospital_closed`,
`doctor_not_working_today`, `doctor_away`, `doctor_not_bookable`,
`monthly_limit_reached`; `409 already_booked_that_day`. Undo: `422 walk_in_undo`,
`invalid_status_change`.

### Fees and no-shows

`/payment` takes `{ "method": "Card" }`; `/waive-fee` takes `{ "note": "Hospital staff" }`
(`400` on `note` if empty). Errors: `422 fee_already_settled`,
`appointment_closed`. `/no-show`: `422 too_early_for_no_show`. `/no-shows`
answers `{ "marked": 3 }`.

### Queues

`GET /desk/queues` and `GET /me/doctor/day` answer days like:

```json
{ "doctor": { "id": "…", "fullName": "Dr Hamid Raza", "departmentName": "Medicine" }, "date": "2027-01-04",
  "nowSeeing": { "…": "an appointment" }, "waiting": [ "…in token order" ], "notArrived": [ "…" ],
  "finished": [ "…completed and no-shows" ], "averageWaitMinutes": 12 }
```

`POST /me/doctor/queue/next` answers the appointment now in consultation.
Errors: `422 queue_empty`, `409 finish_current_first`, `422 not_today`,
`404` for another doctor's appointment, `422 no_doctor_profile`.

`GET /queue-board`:

```json
[ { "doctorId": "…", "doctorName": "Dr Hamid Raza", "departmentName": "Medicine",
    "nowSeeing": 4, "next": [5, 6, 8], "waiting": 3 } ]
```

## 3.13 The visit record (Stage 6)

Explained in [chapter 14](14-visit-record.md).

### Saving a draft

`PUT /me/doctor/appointments/{id}/visit`:

```json
{ "vitals": { "temperatureC": 38.4, "pulsePerMinute": 96, "systolicMmHg": 124, "diastolicMmHg": 82,
              "respiratoryRatePerMinute": null, "oxygenSaturationPercent": 95, "weightKg": 62, "heightCm": 160 },
  "chiefComplaint": "Cough and fever for five days",
  "clinicalNotes": "Crackles at the right base.",
  "diagnoses": [ { "description": "Community-acquired pneumonia", "code": "J18.9" } ],
  "prescription": [ { "medicine": "Azithromycin 500 mg", "dose": "1 tablet", "frequency": "once a day",
                      "durationDays": 3, "instructions": null, "allergyOverrideReason": null } ],
  "adviceToPatient": "Drink plenty of fluids.", "followUpDate": "2027-01-11", "followUpNote": "Recheck chest" }
```

Answers the visit (`status` `Draft` or `Final`, `bodyMassIndex`, `addenda`,
`signedAt`). Errors: `400` with fields such as `vitals.temperatureC`,
`diagnoses[0].code`, `prescription[1].dose`, `followUpDate`; `400
allergy_warning` with `prescription[i].allergyOverrideReason`; `422
visit_not_open`, `visit_signed`, `visit_incomplete` (sign), `visit_not_signed`
(addendum on a draft); `404` for another doctor's appointment.

`GET …/visit` answers `{ "appointment": {…}, "patient": {…with allergies},
"visit": {…} | null, "canWrite": true }`.

### Patients and the desk

`GET /me/visits` answers summaries with `patientName`, `doctorName`,
`departmentName`, `vitals`, `chiefComplaint`, `diagnoses`, `prescription`,
`adviceToPatient`, `followUpDate`, `followUpNote`, `addenda` (text) and
`signedAt`, and no clinical notes. Drafts and other people's visits are `404`.

`GET /desk/follow-ups` answers
`[{ "visitId", "patient": {…}, "doctor": {…}, "dueDate", "visitDate", "bookedAppointmentId", "bookedFor" }]`.

## 3.14 Messages (Stage 7)

Explained in [chapter 15](15-reminders-and-messages.md). Settings gain
`"sendReminders": true`.

`GET /admin/messages?status=Failed&page=1&pageSize=50` answers a page of:

```json
{ "id": "…", "kind": "Reminder24Hours", "channel": "Sms", "recipient": "+923451234567",
  "subject": "Reminder: Dr Hamid Raza, Monday 4 January 2027 at 9:00 am", "body": "Dear …",
  "status": "Failed", "sendAfter": "…", "sentAt": null, "attempts": 5, "lastError": "SmtpException: …", "createdAt": "…" }
```

Kinds: `BookingConfirmed`, `AppointmentMoved`, `AppointmentCancelled`,
`Reminder24Hours`, `Reminder2Hours`, `FollowUpDue`, `VisitSummaryReady`,
`PasswordResetCode`. Statuses: `Pending`, `Sent`, `Failed`, `Cancelled`,
`Skipped`. A reset code's body is never returned. Retry errors: `422 not_failed`,
`422 sensitive_message`.

## 3.15 Reports (Stage 8)

Explained in [chapter 16](16-dashboards-and-reports.md). Hospital reports need
management or manager; managers are limited to their departments
(`403 not_your_department`).

| Method and path | Who | Answer |
| --- | --- | --- |
| `GET /h/{slug}/reports/overview?from&to&departmentId` | Management, manager | `HospitalReport` |
| `GET /h/{slug}/reports/overview.csv?from&to&departmentId` | Management, manager | `text/csv`, one row per doctor per day; audited as `Export` |
| `GET /h/{slug}/reports/today` | Management, manager | `TodayReport` |
| `GET /platform/reports/overview` | Platform owner | `PlatformReport` |

`HospitalReport`:

```json
{ "from": "2026-11-22", "to": "2026-12-21", "departmentId": null,
  "totals": { "total": 412, "booked": 30, "checkedIn": 2, "inConsultation": 1, "completed": 340,
              "cancelled": 22, "noShows": 17, "walkIns": 61, "online": 190, "desk": 161,
              "noShowRate": 0.048, "cancellationRate": 0.053 },
  "uniquePatients": 301, "newPatients": 88, "averageWaitMinutes": 21,
  "byDay": [{ "date": "2026-11-22", "counts": { … } }],
  "byDepartment": [{ "departmentId": "…", "department": "General Medicine", "counts": { … } }],
  "byDoctor": [{ "doctorId": "…", "doctor": "Dr Ayesha Malik", "department": "General Medicine",
                 "counts": { … }, "averageWaitMinutes": 18, "averageConsultationMinutes": 9 }],
  "fees": { "collected": 512000, "byMethod": [{ "method": "Cash", "count": 300, "amount": 450000 }],
            "waivedCount": 4, "waivedAmount": 6000, "unpaidCount": 2, "unpaidAmount": 3000 } }
```

`TodayReport`: `{ "date", "doctors": [{ "doctorId", "doctor", "department", "booked", "waiting", "inConsultation", "seen", "noShows", "averageWaitMinutes", "longestWaitingMinutes" }], "waiting", "seen", "noShows", "stillToArrive", "weekAhead": [{ "date", "counts" }] }`.

`PlatformReport`: `{ "hospitals", "activeHospitals", "patients", "appointmentsThisMonth", "appointmentsLastMonth", "byHospital": [row], "nearLimits": [row] }`,
where a row is `{ "hospitalId", "name", "slug", "status", "plan", "activeStaff", "maxStaff", "activeDoctors", "maxDoctors", "patients", "appointmentsThisMonth", "maxMonthlyAppointments", "monthlyUsage", "lastLoginAt" }`.

Errors: `400` with `errors.from` (start after end) or `errors.to` (more than 366
days); `403 not_your_department`.

## 3.16 Two-step login and limits (Stage 9)

Explained in [chapter 17](17-security-hardening.md). `…` is `/api/v1/platform`
or `/api/v1/h/{hospital}`.

| Method and path | Who | Body | Answer |
| --- | --- | --- | --- |
| `POST …/auth/login` | Anyone | `{ phone, password }` | `{ me }` as before, or `{ "twoStepRequired": true, "challenge", "expiresAt" }` with no cookie |
| `POST …/auth/login/two-step` | Anyone | `{ challenge, code }` | `{ me }` and the session cookie |
| `GET …/auth/two-step` | Signed in | | `{ enabled, recoveryCodesLeft }` |
| `POST …/auth/two-step/setup` | Signed in | | `{ sharedKey, authenticatorUri }` |
| `POST …/auth/two-step/enable` | Signed in | `{ code }` | `{ codes: [10 recovery codes] }` |
| `POST …/auth/two-step/recovery-codes` | Signed in | `{ password }` | `{ codes }` |
| `POST …/auth/two-step/disable` | Signed in | `{ password }` | `204` |
| `POST /h/{hospital}/staff/{id}/reset-two-step` | Management | | The staff summary |

"Me" and staff summaries gain `twoStepEnabled`. Errors: `401 two_step_expired`,
`401 invalid_code`, `403 locked_out`, `409 two_step_already_on`, `400` with
`errors.code` or `errors.password`, `422 two_step_off`, `422 use_own_two_step`.

Login, two-step, sign-up and reset-password answer `429 too_many_requests` with
`Retry-After` after 10 tries a minute from one address; asking for a reset code,
after 5 per 15 minutes; any request, after 1,200 a minute.

Every API answer carries `X-Content-Type-Options`, `X-Frame-Options`,
`Referrer-Policy` and `Content-Security-Policy`, and `/api` answers
`Cache-Control: no-store`.