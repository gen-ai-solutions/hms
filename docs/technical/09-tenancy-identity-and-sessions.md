# 9. Hospitals, isolation, identity and sessions

How the platform keeps many hospitals apart and how people sign in. Added in
Stage 1. Decisions: [ADR-0020](../decisions/0020-hospital-addresses-and-routing.md),
[ADR-0021](../decisions/0021-hospital-isolation-two-locks.md),
[ADR-0022](../decisions/0022-server-side-sessions.md),
[ADR-0023](../decisions/0023-phone-login-and-password-policy.md).

## 9.1 Hospitals (tenants)

`Hms.Domain.Hospitals.Hospital` is one customer hospital and the only table without
a `hospital_id`.

| Field | Rules |
| --- | --- |
| `Name` | 2 to 120 characters, trimmed |
| `Slug` | Address name: 3 to 40 of `a-z`, `0-9`, single `-`; starts and ends with a letter or digit; reserved words refused (`platform`, `api`, `admin`, ...); lowercased; **never changes** |
| `Status` | `Active` → `Paused` → `Active`; `Active`/`Paused` → `Removed` (final) |
| `Plan`, `Limits` | `Basic` (10 doctors, 25 staff, 3,000 appointments a month), `Standard` (50, 120, 20,000), `Premium` (no limits); limits can be overridden per hospital; doctors may not exceed staff |
| `TimeZoneId` | IANA name, default `Asia/Karachi`; validated against the server's time zone database |
| `ContactPhone`, `ContactEmail`, `Address`, `City` | Optional; phone normalised to E.164; email shape-checked |
| `Version` | PostgreSQL `xmin`, so two simultaneous edits cannot silently overwrite each other (`409 concurrent_update`) |

What each status means:

| Status | Public page | Logins | Data |
| --- | --- | --- | --- |
| Active | Works | Work | Readable and writable |
| Paused | `403 hospital_paused` ("service paused") | Refused (every hospital endpoint answers 403) | Kept untouched |
| Removed | `404 hospital_not_found` | Refused | Kept for legal retention; the slug can never be reused |

## 9.2 Choosing the scope of a request

`TenantResolutionMiddleware` runs after authentication and before authorization:

```
/api/v1/h/{hospital}/...  ─► look up slug (cached 30 s, cache dropped on any platform change)
                              ├─ unknown or Removed ─► 404 hospital_not_found
                              ├─ Paused             ─► 403 hospital_paused
                              ├─ signed in to another hospital (or as platform owner)
                              │     ├─ endpoint allows anonymous ─► treat as anonymous
                              │     └─ otherwise                 ─► 403 wrong_hospital
                              └─ ITenantContext.UseHospital(hospital)
/api/v1/platform/...      ─► ITenantContext.UsePlatform()
anything else             ─► scope stays None (no hospital data visible)
```

`ITenantContext` (scoped, one per request or job):

| Scope | Hospital-owned rows visible | Users visible | Entered by |
| --- | --- | --- | --- |
| `None` | none | platform users only | default |
| `Hospital` | that hospital's | that hospital's | tenant middleware |
| `Platform` | none | platform users | tenant middleware for `/platform` |
| `System` | all | all | trusted code only (seeding, scheduled jobs, platform-wide counts) |

The hospital cannot change within a request: `UseHospital` with a different
hospital throws.

## 9.3 First lock: EF Core

In `HmsDbContext.OnModelCreating`, every entity implementing `IHospitalOwned` gets
a global query filter built by `HospitalFilter`:

```csharp
e => IsSystemScope || e.HospitalId == CurrentHospitalId   // CurrentHospitalId is null outside a hospital
```

`CurrentHospitalId` and `IsSystemScope` are properties of the context instance;
EF Core reads them on every query, so one model serves every request.

`SaveChanges` (all overloads) runs `StampAndGuardHospitalIds`:

1. New hospital-owned rows get the current hospital's id; with no hospital in
   scope the save throws.
2. Outside the system scope, a new or changed row whose hospital is not the current
   one makes the whole save throw.
3. Changing a row's `hospital_id` always throws.
4. Users are checked the same way.

## 9.4 Second lock: PostgreSQL row-level security

`TenantConnectionInterceptor` runs on every connection open:

```sql
SELECT set_config('app.scope', @scope, false), set_config('app.hospital_id', @hospital, false)
```

Migrations call `migrationBuilder.EnableHospitalIsolation("table")` for each
hospital-owned table, which runs:

```sql
ALTER TABLE <t> ENABLE ROW LEVEL SECURITY;
ALTER TABLE <t> FORCE ROW LEVEL SECURITY;
CREATE POLICY hospital_isolation ON <t>
  USING      (current_setting('app.scope', true) = 'system'
              OR hospital_id = NULLIF(current_setting('app.hospital_id', true), '')::uuid)
  WITH CHECK (same condition);
```

`users` also allows rows with no hospital in the `platform` scope (the platform owner).

**Roles.** Superusers bypass row-level security, so the API connects as `hms_app`
(`NOSUPERUSER NOBYPASSRLS`), created by `ops/postgres/init/10-app-role.sh`, with
default privileges on tables the owner creates. Migrations run as the owner
through `ConnectionStrings:HmsMigrations`. Integration tests use the same setup.

**Safety net.** `HospitalIsolationTests.Every_table_with_a_hospital_id_has_forced_row_level_security`
fails if any table with a `hospital_id` column lacks forced row-level security
(only `user_sessions`, which holds no patient data, is exempt).

## 9.5 Identity

`ApplicationUser` (in `Hms.Application.Identity`) extends Identity's user:

| Field | Meaning |
| --- | --- |
| `HospitalId` | Null only for the platform owner |
| `Role` | `PlatformOwner`, `Management`, `Manager`, `Doctor` or `Patient` (stored as text) |
| `UserName` | `{hospital id}:{+phone}` or `platform:{+phone}`, built by code; unique |
| `PhoneNumber` | E.164 |
| `FullName`, `IsActive`, `MustChangePassword`, `CreatedAt`, `LastLoginAt` | |

Identity settings (`AddInfrastructure`): password at least 8 characters with 3
distinct characters, no composition rules, plus `CommonPasswordValidator`
(block list, no 1-2 character repeats, must not contain the last 7 digits of the
user's phone); lockout after 5 failures for 15 minutes.

Tables: `users`, `user_claims`, `user_logins`, `user_tokens` (Identity), plus
`user_sessions` and `data_protection_keys`.

**Platform owner seeding.** `PlatformOwnerSeeder` (a hosted lifecycle service that
runs after migrations) creates the platform owner from `Platform:Owner:Phone`,
`Password`, `FullName` and `MustChangePassword` if no platform owner exists. It
never changes an existing account. In production supply these through
environment variables; with them unset, nothing is created and a warning is logged.

## 9.6 Login and sessions

`AuthService` (in `Hms.Api.Auth`) serves the platform now and every hospital from
Stage 2. Login:

1. Parse the phone; build the user name for the current scope; look the user up
   (only users in scope are visible).
2. Unknown user: hash a dummy password (equal timing) and answer
   `401 invalid_credentials`.
3. `CheckPasswordSignInAsync` with lockout (retried on a concurrency conflict, so
   simultaneous logins from two devices both work). Locked: `403 locked_out`.
   Wrong: `401 invalid_credentials`.
4. Disabled account (checked only after the right password): `403 account_disabled`.
5. Two-step login on (Stage 9): answer a signed challenge and stop; the code step
   finishes the login ([chapter 17](17-security-hardening.md)).
6. Record the last login time; start a `UserSession`; issue the cookie.

The cookie (`hms_session`, scheme `hms`) is `HttpOnly`, `SameSite=Strict`, not
sliding, and expires with the session's absolute limit. It carries the claims
`sub`, `role`, `name`, `hospital_id`, `sid` and `must_change_password`.

On every request `OnValidatePrincipal` asks `ISessionService.ValidateAndTouchAsync`
whether the session is still valid:

| Limit | Staff and platform owner | Patients |
| --- | --- | --- |
| Idle | 30 minutes | 8 hours |
| Absolute | 12 hours | 7 days |

Sessions end on logout, on a password change (other sessions only), when an
account is disabled (Stage 2), when two-step login is turned on (other sessions
only) and when management turns it off for someone (Stage 9).

**Temporary passwords.** While `must_change_password` is true, every policy except
`signed-in` fails with `403 password_change_required`; only "me", "change
password" and "log out" work.

## 9.7 In the web app

- Every API call goes through `src/lib/api/server.ts` on the Next.js server.
- The browser holds `hms_s_platform` (path `/platform`) or `hms_s_<hospital>`
  (path `/<hospital>`): `HttpOnly`, `Secure` in production, `SameSite=Lax`, expiring
  with the session. `apiFetch` forwards it to the API as `hms_session`.
- `requirePlatformUser()` sends people without a session to the login page and
  people with a temporary password to the change-password page.
