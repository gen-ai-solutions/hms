# 6. Design patterns

Each pattern in use, where it lives in the code, what problem it solves here,
and the decision record that explains why it was chosen over the alternatives.
Patterns planned for later stages are listed at the end so the direction is
visible now.

## 6.1 Architectural patterns

### Layered ("clean") architecture inside a modular monolith

- **Where:** `Hms.Domain` → `Hms.Application` → `Hms.Infrastructure` / `Hms.Api`.
- **What it does:** business rules sit in the centre and depend on nothing; the
  database and HTTP are details at the edge.
- **Why here:** hospital rules (who may see a record, which status changes are
  allowed, how slots are made) must be testable without a web server or a
  database, and must not change when the hosting or a library changes. One
  deployable application (a monolith) keeps operations simple for a small team;
  clear project boundaries keep it from turning into a tangle.
- **Decision:** [ADR-0004](../decisions/0004-layered-architecture.md).

### Single origin / backend-for-frontend forwarding

- **Where:** `frontend/next.config.ts` rewrites.
- **What it does:** the browser calls only the web app; the web app forwards API
  calls.
- **Why here:** no CORS, first-party secure cookies for login, and the API can
  stay off the public internet.
- **Decision:** [ADR-0012](../decisions/0012-single-origin-via-rewrites.md).

## 6.2 Backend patterns

### Dependency injection (constructor injection)

- **Where:** everywhere; registrations in `AddApplication()` and
  `AddInfrastructure()`; consumers take dependencies through constructors
  (`SystemInfoService`) or endpoint parameters (`SystemEndpoints`).
- **Why:** classes declare what they need instead of creating it, so tests swap
  in fakes (a fixed clock, a test database) without changing production code.
- **Lifetimes used:** singleton (`TimeProvider`, `ApplicationMetadata`), scoped
  (`HmsDbContext`, use-case services: one per request).

### Composition root with per-layer registration extensions

- **Where:** `Program.cs` calls `AddApplication()` and `AddInfrastructure()`.
- **Why:** each layer owns its wiring. `Program.cs` reads as a table of contents,
  and a layer can change internally without editing the host.

### Interface + internal implementation (use-case services)

- **Where:** `ISystemInfoService` (public) / `SystemInfoService` (internal).
- **Why:** callers can only depend on the contract; the implementation can be
  replaced or split without breaking them, and tests can fake it.

### Abstract clock

- **Where:** `TimeProvider` injected into `SystemInfoService`;
  `FixedTimeProvider` in tests.
- **Why:** slots, reminders, no-show marking and cut-offs (later stages) all
  depend on "now". Reading time through an abstraction makes those rules
  testable at any date and time, including across Pakistan time-zone edges.

### Options pattern

- **Where:** `DatabaseOptions`, bound from the `Database` section.
- **Why:** strongly typed settings with one source of names and defaults,
  instead of string lookups scattered through the code.

### Hosted lifecycle service for startup work

- **Where:** `DatabaseMigrationHostedService` (`IHostedLifecycleService.StartingAsync`).
- **Why:** runs before the web server accepts requests, fails startup on error,
  and runs identically in the in-memory test host.
- **Decision:** [ADR-0008](../decisions/0008-migrations-on-startup-for-development.md).

### Unit of Work via `DbContext` (no extra repository layer)

- **Where:** `HmsDbContext`.
- **What it does:** EF Core's `DbContext` already is a unit of work (tracks
  changes, saves them in one transaction) and each `DbSet` already is a
  repository.
- **Why no generic repository on top:** it would hide EF Core features we need
  (query filters for hospital isolation, projections, `AsNoTracking`) behind a
  weaker interface and add code to maintain. From Stage 1, Application gets a
  narrow interface over the `DbContext` so use cases do not reference EF Core
  directly.
- **Decision:** [ADR-0006](../decisions/0006-postgresql-and-ef-core.md).

### Configuration-per-entity (assembly scanning)

- **Where:** `modelBuilder.ApplyConfigurationsFromAssembly(...)` in `HmsDbContext`.
- **Why:** each table's mapping lives in its own small class; adding a table
  never means editing a growing `OnModelCreating`.

### Entity base type with identity equality

- **Where:** `Hms.Domain.Common.Entity`.
- **Why:** a consistent id strategy (version 7 GUIDs) and equality by identity
  for every stored concept.
- **Decision:** [ADR-0007](../decisions/0007-version-7-guid-ids.md).

### Minimal API endpoint modules

- **Where:** `Endpoints/*Endpoints.cs`, one static class and one `Map...`
  extension per feature area, grouped under `/api/v1` with `MapGroup`.
- **Why:** less ceremony than controllers, fast, and each feature's routes are
  in one place. Groups let later stages apply authorization and hospital
  resolution to a whole set of endpoints at once.
- **Decision:** [ADR-0005](../decisions/0005-minimal-apis.md).

### Problem details for every error

- **Where:** `AddProblemDetails`, `UseExceptionHandler`, `UseStatusCodePages`.
- **Why:** one predictable error shape for the screens, with a `traceId` that
  links a user's report to the server log, and no leaked internals.
- **Decision:** [ADR-0009](../decisions/0009-problem-details-errors.md).

### Health check probes (liveness and readiness)

- **Where:** `HealthEndpoints`, `HealthResponseWriter`, the `database` check.
- **Why:** container platforms restart on failed liveness and hold traffic on
  failed readiness; separating them stops a database blip from causing restart
  loops.
- **Decision:** [ADR-0010](../decisions/0010-health-probes.md).

### Compile-time logging

- **Where:** `[LoggerMessage]` in `DatabaseMigrationHostedService`.
- **Why:** structured log fields with no runtime formatting cost, as the .NET
  performance analyzers recommend.

### Multi-tenancy: shared tables, tenant resolver, two locks (Stage 1)

- **Where:** `TenantResolutionMiddleware`, `ITenantContext`, `HmsDbContext` query filters and `StampAndGuardHospitalIds`, `TenantConnectionInterceptor`, `RowLevelSecurity`.
- **Why:** one database for all hospitals is simple to run; two independent
  locks make a cross-hospital leak require two separate bugs.
- **Decision:** [ADR-0021](../decisions/0021-hospital-isolation-two-locks.md).

### Expression-built global query filters

- **Where:** `HmsDbContext.HospitalFilter` builds `e => IsSystemScope || e.HospitalId == CurrentHospitalId` for every `IHospitalOwned` type.
- **Why:** a new hospital-owned entity is protected the moment it implements the
  interface; nobody has to remember to add a filter.

### Fail-closed defaults

- **Where:** no scope means no hospital rows; a removed hospital is 404; unknown
  phone numbers get the same answer as wrong passwords; health and error
  responses carry no internals.
- **Why:** when something is missing or unexpected, the safe outcome is "show
  nothing", never "show everything".

### Server-side session store

- **Where:** `UserSession`, `SessionService`, cookie `OnValidatePrincipal`.
- **Why:** reliable idle timeout through a server-rendered frontend, and instant
  revocation. [ADR-0022](../decisions/0022-server-side-sessions.md).

### Cache-aside lookup with invalidation

- **Where:** `HospitalDirectory` (memory cache, 30 seconds, misses cached) invalidated by `PlatformHospitalService`.
- **Why:** every hospital request needs the hospital; one cached lookup instead
  of a query per request, and a pause takes effect immediately on this instance.

### Optimistic concurrency

- **Where:** `Hospital.Version` mapped to PostgreSQL `xmin`; Identity's concurrency stamp with a bounded retry on login.
- **Why:** two people editing the same record cannot silently overwrite each
  other; the second gets `409 concurrent_update`.

### Save interceptor for cross-cutting writes (Stage 2)

`AuditSaveChangesInterceptor` adds audit entries inside the same `SaveChanges`
as the change, so no service has to remember to write them and a change never
exists without its entry. Marker interface: `IAuditable`.

### Atomic counter row (Stage 2)

`hospital_counters` with `INSERT … ON CONFLICT DO UPDATE … RETURNING` gives
per-hospital numbers without gaps or repeats; the row lock serialises
concurrent callers.

### Tolerant reader for request bodies, strict domain checks (Stage 2)

Requests accept phone numbers and CNICs in any common spelling; the domain turns
them into one canonical form before anything is stored or compared.

### Pure domain function for free slots (Stage 4)

`SlotCalculator.FreeSlots` takes plain values (schedule, slot length, dates,
zone, holidays, busy spans, earliest start) and returns slots, with no database
or clock access. The same function shows slots and checks a chosen time, so the
two cannot disagree. See [ADR-0032](../decisions/0032-free-slots-as-a-pure-function.md).

### Database constraint as the last word on races (Stage 4)

The application checks a slot first for a clear message, but correctness under
concurrency comes from PostgreSQL exclusion constraints. The error handler turns
the database's refusal into a `409` with a specific code. See
[ADR-0031](../decisions/0031-exclusion-constraints-against-double-booking.md).

### Transition table for status (Stage 4)

`AppointmentTransitions` lists every allowed status change in one dictionary.
Domain methods (`Cancel`, `Move`) consult it, so every screen and rule agrees on
what can happen next.

### Check, then take a number (Stage 5)

Token and receipt numbers come from an atomic counter. Services call
`EnsureCanMove` or `EnsureFeeCanBeSettled` before taking a number, so a refused
request never uses one up, and unique indexes back up both sequences.

### Partial unique index as a "one at a time" rule (Stage 5)

"A doctor sees one patient at a time" is a unique index on `doctor_id` filtered
to `status = 'InConsultation'`. The service checks first for a clear message;
the index settles races between two tabs.

### Answer shapes per audience (Stage 6)

Doctors, patients and the desk get different types for the same visit
(`VisitDto`, `PatientVisitDto`, `FollowUpDto`). What an audience may not see is
not in its type at all, rather than hidden by the screen.

### Marker interface for sensitive audit (Stage 6)

`IClinicalRecord` tells the audit interceptor to keep field names and drop
values, so any future clinical entity is protected by implementing it.

### Transactional outbox with competing consumers (Stage 7)

Messages are written with the change they describe and sent later by a
dispatcher that claims rows with `FOR UPDATE SKIP LOCKED`, so any number of API
instances can share the work. See [ADR-0041](../decisions/0041-transactional-outbox-for-messages.md).

### Adapters for message channels (Stage 7)

`IMessageSender` per channel and provider (SMTP, log; SMS providers later),
chosen by configuration. Code that queues messages never knows which is used.

### Check again before acting (Stage 7)

A queued reminder is checked against the current state when it is due (still
booked? follow-up already booked?), so the queue never has to be perfectly
tidy.

### Read model computed on request (Stage 8)

Reports are a separate read model (`ReportModels`) built from a narrow
projection of appointments when asked for, not from the write model's entities
and not from a stored copy. That keeps clinical data out by construction and
keeps figures current ([ADR-0044](../decisions/0044-reports-from-appointments-on-read.md)).

### Narrow elevation of scope (Stage 8)

The platform report widens the tenant scope to system for a few aggregate,
read-only queries, after the request has been checked as the platform owner's
([ADR-0045](../decisions/0045-platform-usage-by-aggregate-system-queries.md)).

### Stateless signed token for a multi-step flow (Stage 9)

The second login step is carried by a protected, time-limited token instead of a
server-side record or a cookie ([ADR-0048](../decisions/0048-signed-login-challenge.md)).

### Defence in depth at the edge (Stage 9)

Rate limits per client address on top of per-account lockout; strict headers on
both the API and the web app ([ADR-0049](../decisions/0049-rate-limits-per-client-address.md),
[ADR-0050](../decisions/0050-security-headers-and-content-security-policy.md)).

## 6.3 Frontend patterns

### Server Components first, streaming with Suspense

- **Where:** `app/page.tsx` (`<Suspense>` around `LiveSystemStatus`).
- **Why:** pages arrive fast with their static shell; slow data streams in
  without blocking. Data fetching on the server keeps API addresses and, later,
  session handling out of the browser.

### Presentational and data components

- **Where:** `SystemStatusCard` (presentational) vs `LiveSystemStatus` (fetches).
- **Why:** the presentational part can be tested in every state without a
  network; the data part stays tiny.

### Graceful degradation (never-throw data access)

- **Where:** `getSystemStatus()` returns `{ api: "offline" }` on any failure.
- **Why:** a hospital screen should explain what is wrong rather than crash
  with an error page.

### Backend-for-frontend with a data-access layer

- **Where:** `lib/api/server.ts` (only module that calls the API), `lib/session.ts` (`requirePlatformUser`).
- **Why:** session cookies never meet browser JavaScript, and every page checks
  the signed-in user in one place.

### Server actions returning form state

- **Where:** `app/platform/actions.ts`, forms using `useActionState`.
- **Why:** forms work without client-side fetch code; API field errors appear
  next to the right fields; redirects only after success.

### Injectable `fetch`

- **Where:** `getSystemStatus(baseUrl, fetchFn)`.
- **Why:** tests pass a fake `fetch`, so no network or mocking library is needed.

### Message catalog with a typed shape

- **Where:** `i18n/messages/en.ts`, `Messages` type, `getMessages()`.
- **Why:** all text in one place per language; TypeScript guarantees an Urdu
  catalog has every key.
- **Decision:** [ADR-0013](../decisions/0013-i18n-ready-from-day-one.md).

## 6.4 Build and test patterns

| Pattern | Where | Why |
| --- | --- | --- |
| Central package management | `Directory.Packages.props` | One version per package across all projects; upgrades in one place ([ADR-0016](../decisions/0016-strict-builds-and-central-packages.md)) |
| Shared build properties | `Directory.Build.props` | Every project gets the same strictness automatically |
| Multi-stage Docker builds | both Dockerfiles | Small runtime images without SDKs; cached dependency layers |
| Shared test fixture | `PostgresFixture` + `PostgresTestGroup` | One real database container per test run instead of one per test |
| In-memory host for API tests | `HmsApiFactory : WebApplicationFactory<Program>` | Tests run the real startup, middleware and DI |
| Test doubles by subclassing | `FixedTimeProvider` | Simple, explicit fakes without a mocking library |

## 6.5 Planned patterns (later stages)

| Pattern | Stage | Purpose |
| --- | --- | --- |
| Role- and relationship-based authorization policies | 2 | "A doctor sees a patient only if booked with them"; checked on the server |
| Audit trail via EF Core interceptor (append-only table) | 2 | Every create, change and view of a patient record is logged |
