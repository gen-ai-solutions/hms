# 2. Backend services

Every backend project, class and service as of Stage 1, what it does, how it is
wired, and how to extend it. Paths are relative to `backend/src/`.

## 2.1 Solution structure

| Project | Type | Purpose |
| --- | --- | --- |
| `Hms.Domain` | Class library | Business concepts and rules. No dependencies at all. |
| `Hms.Application` | Class library | Use cases. Depends on Domain and DI abstractions only. |
| `Hms.Infrastructure` | Class library | EF Core + PostgreSQL, migrations, health checks. |
| `Hms.Api` | ASP.NET Core web app | HTTP endpoints, middleware, startup. |
| `Hms.UnitTests` | xUnit v3 test app | Fast tests of Domain and Application. |
| `Hms.IntegrationTests` | xUnit v3 test app | The real API against a real PostgreSQL in Docker. |

Shared build settings (in the repository root) apply to every project:

| File | What it sets |
| --- | --- |
| `global.json` | .NET SDK 10.0.100 or a later 10.0 feature band; tests run on Microsoft.Testing.Platform |
| `Directory.Build.props` | `net10.0`, nullable reference types on, implicit usings, **warnings as errors**, recommended analyzers, code style enforced in build, version `0.1.0` |
| `Directory.Packages.props` | Every NuGet package version (central package management) |
| `.editorconfig` | Formatting and naming rules; enforced by the build and by `dotnet format` in CI |
| `dotnet-tools.json` | Local tools: `dotnet-ef` 10.0.16 (run `dotnet tool restore`) |

NuGet packages (all on the .NET 10 line):

| Package | Version | Used by | Why |
| --- | --- | --- | --- |
| Microsoft.AspNetCore.OpenApi | 10.0.16 | Api | Generates the OpenAPI document |
| Scalar.AspNetCore | 3.6.0 | Api | Browsable API reference at `/scalar` (Development) |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.16 | Application | `IServiceCollection` without depending on ASP.NET Core |
| Microsoft.EntityFrameworkCore | 10.0.16 | Infrastructure | ORM |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | Infrastructure | PostgreSQL provider |
| EFCore.NamingConventions | 10.0.1 | Infrastructure | snake_case table and column names |
| Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore | 10.0.16 | Infrastructure | Database health check |
| Microsoft.EntityFrameworkCore.Design | 10.0.16 | Infrastructure, Api (design time only) | `dotnet ef` migrations tooling |
| xunit.v3 | 4.0.4 | Tests | Test framework |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.16 | Integration tests | Runs the API in memory |
| Testcontainers.PostgreSql | 4.17.0 | Integration tests | Real PostgreSQL in Docker |

## 2.2 Hms.Domain

### `Common/Entity` (abstract class)

Base type for everything stored with its own identity (hospital, patient,
appointment, ...).

| Member | Description |
| --- | --- |
| `Guid Id` | Unique id. Set once, at construction. |
| `Entity()` | Creates a new **version 7 GUID** with `Guid.CreateVersion7()`. |
| `Entity(Guid id)` | Rehydrates an existing entity. Throws `ArgumentException` for `Guid.Empty`. |
| `Equals`, `==`, `!=`, `GetHashCode` | Two entities are equal when they are the same runtime type **and** have the same id. |

Why v7 GUIDs: they start with a timestamp, so new ids sort after old ones and
PostgreSQL's primary key index grows at the end instead of being written at
random places, while any part of the system (including the screens or a future
offline client) can still create ids without a database round trip.
Decision: [ADR-0007](../decisions/0007-version-7-guid-ids.md).

Why identity equality: two objects loaded separately that represent the same
appointment must compare equal; comparing all fields would make an edited and an
unedited copy of the same appointment "different things". The type check stops a
patient and a doctor that happen to share an id from comparing equal.

## 2.3 Hms.Application

### `SystemStatus/ISystemInfoService` and `SystemInfoService`

The first use case, kept small on purpose to set the pattern later use cases
follow.

```csharp
public interface ISystemInfoService { SystemInfo GetSystemInfo(); }

internal sealed class SystemInfoService(ApplicationMetadata metadata, TimeProvider timeProvider)
    : ISystemInfoService
```

| Aspect | How |
| --- | --- |
| Public surface | The interface and its result record. The implementation is `internal`, so other projects can only use it through the interface. |
| Dependencies | Passed through the constructor (primary constructor syntax). |
| Clock | `TimeProvider`, so tests use a fixed clock (`SystemInfoServiceTests`). |
| Lifetime | Scoped (one instance per HTTP request). |

### `SystemStatus/SystemInfo` (record)

`SystemInfo(string Name, string Version, DateTimeOffset ServerTimeUtc)` — the
result. Records give value equality and immutability for free.

### `SystemStatus/ApplicationMetadata` (record)

`ApplicationMetadata(string Name, string Version)`, created once by the host in
`Program.cs` from the API assembly's `AssemblyInformationalVersion` (for example
`0.1.0+<git commit>` when built from a git checkout) and registered as a singleton.

### `DependencyInjection.AddApplication()`

Registers the layer:

| Service | Implementation | Lifetime |
| --- | --- | --- |
| `TimeProvider` | `TimeProvider.System` (only if nothing else registered one) | Singleton |
| `ISystemInfoService` | `SystemInfoService` | Scoped |

`TryAddSingleton` lets tests register a fake clock first.

`AssemblyInfo.cs` makes internals visible to `Hms.UnitTests` so tests can build
`SystemInfoService` directly.

## 2.4 Hms.Api

### 2.4.1 `Program.cs`: the startup and middleware pipeline

Startup, in order:

1. Create the builder (reads configuration, see [§1.6](01-architecture.md#16-configuration)).
2. Outside Development, replace console logging with JSON console logging.
3. Register `ApplicationMetadata` (name `HMS`, version from the assembly).
4. `AddApplication()` then `AddInfrastructure(configuration)`.
5. `AddProblemDetails()` and `AddOpenApi()`.
6. Build the app.

Middleware pipeline, in the order a request passes through it:

| # | Middleware / mapping | Effect |
| --- | --- | --- |
| 1 | `UseExceptionHandler()` + `AppExceptionHandler` | Expected failures → 400/401/403/404/409/422 problem details; anything else → `500` with no exception text |
| 2 | `UseStatusCodePages()` | Empty `4xx`/`5xx` responses get a problem-details body |
| 3 | `MapOpenApi()`, `MapScalarApiReference()` | Development only: `/openapi/v1.json` and `/scalar` |
| 4 | `UseRouting()` | Matches the endpoint (route values such as `{hospital}` become available) |
| 5 | `UseAuthentication()` | Reads the `hms_session` cookie; validates the server-side session |
| 6 | `TenantResolutionMiddleware` | Chooses the request's scope (hospital, platform or none) |
| 7 | `UseAuthorization()` | Applies the endpoint's policy; failures answered by `ProblemAuthorizationResultHandler` |
| 8 | Endpoints | Health, `/api/v1/system`, `/api/v1/platform`, `/api/v1/h/{hospital}` |

Then `RunAsync()` starts the host. Hosted services start first (including
migrations, see §2.5.3), then Kestrel begins listening.

In .NET 10 the `Program` class generated from top-level statements is public,
which is what lets `WebApplicationFactory<Program>` start the app in tests.

### 2.4.2 `Endpoints/HealthEndpoints`

`MapHealthEndpoints(this IEndpointRouteBuilder)` maps the two probes:

| Path | Checks run | Healthy | Unhealthy |
| --- | --- | --- | --- |
| `/health/live` | none (`Predicate = _ => false`) | `200` | never, unless the process cannot answer at all |
| `/health/ready` | checks tagged `ready` (currently `database`) | `200` | `503` |

Liveness deliberately runs no checks: if the database is slow, restarting the
API would not help and would only drop in-flight requests. Readiness tells a
load balancer to hold traffic until the database is back.
Decision: [ADR-0010](../decisions/0010-health-probes.md).

### 2.4.3 `HealthChecks/HealthResponseWriter`

Writes a compact JSON body for both probes:

```json
{ "status": "Healthy", "totalDurationMs": 4.2,
  "checks": [ { "name": "database", "status": "Healthy", "durationMs": 3.9 } ] }
```

It never writes exception messages or descriptions, because health endpoints
are unauthenticated and error text can reveal connection details.

### 2.4.4 `Endpoints/SystemEndpoints`

`MapSystemEndpoints(this RouteGroupBuilder api)` adds a `/system` group tagged
`System` with `GET /info` (name `GetSystemInfo`). The handler takes
`ISystemInfoService` as a parameter (injected by minimal APIs) and returns
`TypedResults.Ok(...)`; typed results let the OpenAPI document describe the
response shape automatically.

**Pattern for new endpoints:** one static class per feature area in
`Endpoints/`, one `Map<Feature>Endpoints` extension method, mapped under the
`/api/v1` group in `Program.cs`. Handlers stay thin: they translate HTTP to a
use-case call and back. Decision: [ADR-0005](../decisions/0005-minimal-apis.md).

### 2.4.5 Settings files

| File | Contents |
| --- | --- |
| `appsettings.json` | Log levels (EF Core SQL at `Warning`), empty connection string, migrations off |
| `appsettings.Development.json` | Local Docker database connection string, migrations on |
| `Properties/launchSettings.json` | `http` profile on `http://localhost:5080`, `Development` |

## 2.5 Hms.Infrastructure

### 2.5.1 `Persistence/HmsDbContext`

The single EF Core `DbContext`. In Stage 0 it has no tables. `OnModelCreating`
calls `ApplyConfigurationsFromAssembly`, so each future table is added as its
own `IEntityTypeConfiguration<T>` class in `Persistence/` without editing the
context. (EF Core logs a one-line warning at startup that no configurations
were found; it disappears when Stage 1 adds the first table.)

Stage 1 adds the hospital (tenant) global query filter here.

### 2.5.2 `Persistence/DatabaseOptions`

Bound from the `Database` configuration section (options pattern).

| Member | Meaning |
| --- | --- |
| `SectionName = "Database"` | Configuration section |
| `ConnectionStringName = "Hms"` | Name under `ConnectionStrings` |
| `ApplyMigrationsOnStartup` | Apply pending migrations while the host starts. On for local and Compose; off for hosted environments, where migrations run as a separate deployment step so several API instances never race. Decision: [ADR-0008](../decisions/0008-migrations-on-startup-for-development.md). |

### 2.5.3 `Persistence/DatabaseMigrationHostedService`

An `IHostedLifecycleService`. In `StartingAsync` (called before *any* hosted
service starts, including the web server) it:

1. returns at once if `ApplyMigrationsOnStartup` is off;
2. creates a DI scope and resolves `HmsDbContext`;
3. logs how many migrations are pending;
4. calls `Database.MigrateAsync()`.

If a migration fails, startup fails, so the API never serves requests against a
half-migrated schema. Running it as a hosted service rather than as code after
`app.Build()` means the in-memory test host runs it exactly like production
(the test host stops `Program.cs` right after `Build()`).

### 2.5.4 `Persistence/Migrations/`

Generated by `dotnet ef`. Stage 0 has `InitialCreate`, which is empty and only
creates the migrations history table `__ef_migrations_history`. Style rules
are switched off for this folder in `.editorconfig` (generated code).

### 2.5.5 `DependencyInjection.AddInfrastructure(services, configuration)`

| Registration | Details |
| --- | --- |
| `DatabaseOptions` | Bound to `Database` |
| `HmsDbContext` | Scoped. Npgsql with the `Hms` connection string (read lazily from `IConfiguration`, so tests can supply it late; a clear error if missing), history table `__ef_migrations_history`, snake_case naming |
| Health check `database` | `AddDbContextCheck<HmsDbContext>`, tagged `ready` (`ReadinessTag`) |
| `DatabaseMigrationHostedService` | Hosted service |

## 2.6 Classes added in Stage 1

Hospital isolation, identity and sessions are explained as a whole in
[chapter 9](09-tenancy-identity-and-sessions.md). This is the class-by-class map.

### Domain

| Class | Purpose |
| --- | --- |
| `Common/Errors.cs` | `AppException` (with a stable `Code`) and its kinds: `ValidationException` (400, field errors), `UnauthorizedException` (401), `ForbiddenException` (403), `NotFoundException` (404), `ConflictException` (409), `BusinessRuleException` (422) |
| `Common/IHospitalOwned` | Marks hospital-owned entities (query filter, stamping, row-level security) |
| `Common/PhoneNumber` | Parses and normalises phone numbers to E.164; `ParseMobile` for logins |
| `Hospitals/Hospital` | The tenant: lifecycle (`Pause`, `Resume`, `Remove`), `ChangePlan`, `UpdateDetails`, `ToLocal` |
| `Hospitals/HospitalSlug` | Address-name rules and reserved words |
| `Hospitals/HospitalPlan`, `PlanLimits` | Plans and their default or custom limits, with validation |
| `Hospitals/Department` | First hospital-owned entity |
| `Identity/UserRole` | The five roles; `IsStaff()` |

### Application

| Type | Purpose |
| --- | --- |
| `Abstractions/IHmsDbContext` | The sets use cases may query ([ADR-0018](../decisions/0018-application-uses-ef-core.md)) |
| `Abstractions/ITenantContext`, `TenantScope`, `HospitalSnapshot` | The request's scope |
| `Abstractions/ICurrentUser` | The signed-in user's id, role and hospital |
| `Abstractions/IHospitalDirectory` | Cached slug → hospital lookup |
| `Abstractions/PagedResult<T>`, `Paging` | Page results; page from 1, size 1 to 100 (default 25) |
| `Identity/ApplicationUser`, `HmsClaims` | The login and the claim names in the cookie |
| `Platform/PlatformHospitalService` | List, get, create, update, change plan, pause, resume, remove; invalidates the directory cache after every change |
| `Hospitals/HospitalProfileService` | Public profile and active departments of the current hospital |

### Infrastructure

| Type | Purpose |
| --- | --- |
| `Tenancy/TenantContext` | Scoped `ITenantContext`; refuses switching hospital mid-request |
| `Tenancy/HospitalDirectory` | Slug lookup with a 30-second memory cache (misses cached too) |
| `Persistence/HmsDbContext` | Identity user context + our sets; query filters; hospital stamping and guards |
| `Persistence/TenantConnectionInterceptor` | Sets `app.scope` and `app.hospital_id` on every connection |
| `Persistence/RowLevelSecurity` | `EnableHospitalIsolation` / `DisableHospitalIsolation` for migrations |
| `Persistence/Configurations/*` | Table mappings: hospitals (limits as columns, `xmin` token), departments, Identity tables renamed, sessions, data protection keys |
| `Persistence/DatabaseMigrationHostedService` | Migrates with `HmsMigrations` (owner) when configured |
| `Identity/SessionService`, `UserSession` | Server-side sessions with idle and absolute limits |
| `Identity/CommonPasswordValidator` | Block list, repeated characters, phone number in password |
| `Identity/PlatformOwnerSeeder`, `PlatformOwnerOptions` | Creates the first platform owner from configuration |

Configuration added: `ConnectionStrings:HmsMigrations`, `Platform:Owner:Phone`,
`Platform:Owner:Password`, `Platform:Owner:FullName`,
`Platform:Owner:MustChangePassword`.

### Api

| Type | Purpose |
| --- | --- |
| `Auth/AuthService` | Login, logout, me, change password (shared by every area) |
| `Auth/AuthModels` | `LoginRequest`, `ChangePasswordRequest`, `MeResponse`, `HospitalRef` |
| `Tenancy/TenantResolutionMiddleware` | See [chapter 9.2](09-tenancy-identity-and-sessions.md#92-choosing-the-scope-of-a-request) |
| `Errors/AppExceptionHandler`, `Problems` | Exception → problem details with `code`; also maps unique-index violations to `409 duplicate` and concurrency conflicts to `409 concurrent_update` |
| `Security/Policies` | `signed-in`, `platform-owner`; every role policy also requires the password to have been changed |
| `Security/PasswordChangedHandler`, `ProblemAuthorizationResultHandler` | Temporary-password gate; 401/403 as problem details |
| `Security/CurrentUser` | `ICurrentUser` from the request's claims |
| `Endpoints/PlatformEndpoints` | `/api/v1/platform/auth/*`, `/api/v1/platform/hospitals/*` |
| `Endpoints/HospitalEndpoints` | The `/api/v1/h/{hospital}` group and its public endpoints |

Enums are sent and received as names (`"Active"`, `"Doctor"`) via
`JsonStringEnumConverter`.

## 2.6.1 Classes added in Stage 2

Explained as a whole in [chapter 10](10-accounts-patients-and-audit.md).

| Layer | Class | Purpose |
| --- | --- | --- |
| Domain | `Patients/Patient`, `PatientAllergy`, `EmergencyContact`, `AllergenCatalog`, `NationalId`, `Sex`, `BloodGroup`, `AllergySeverity` | The patient record and its rules |
| Domain | `Audit/AuditEntry`, `AuditAction`; `Common/IAuditable` | Audit log entries; marker for automatically audited records |
| Application | `Accounts/PatientRegistrationService`, `MedicalRecordNumbers` | Sign-up in one transaction; `MRN-000001` numbers |
| Application | `Accounts/PasswordResetService`, `PasswordResetCode` | Codes and resets |
| Application | `Staff/StaffService`, `StaffModels` | Staff accounts and their rules |
| Application | `Patients/MyPatientsService`, `PatientProfileUpdater`, `PatientModels` | A patient's own and family records; the shared update logic the desk will reuse |
| Application | `Audit/AuditQueryService` | Audit search |
| Application | `Platform/ManagementAccountService` | The platform owner gives a hospital management accounts |
| Application | `Identity/IdentityErrors` | Identity errors as field errors; duplicate user name as `409 phone_registered` |
| Application | `Abstractions/IAuditLog`, `IRequestContext`, `ISessionRevoker`, `IHospitalCounters`, `INationalIdProtector`, `ITemporaryPasswordGenerator`, `IPasswordResetNotifier` | Ports implemented in Infrastructure and Api |
| Infrastructure | `Auditing/AuditContext`, `AuditLog`, `AuditSaveChangesInterceptor` | Writing the audit log |
| Infrastructure | `Persistence/HospitalCounters`, `HospitalCounter` | Running numbers |
| Infrastructure | `Persistence/Configurations/PatientConfiguration.cs` | Mappings for patients (jsonb with value comparers), audit log, reset codes, counters |
| Infrastructure | `Security/NationalIdProtector`, `TemporaryPasswordGenerator` | Encryption and readable temporary passwords |
| Infrastructure | `Identity/LoggingPasswordResetNotifier` | Code delivery until Stage 7 (removed in Stage 7) |
| Api | `Endpoints/HospitalAccountEndpoints` | Auth, my records, staff, allergens, audit |
| Api | `Requests/RequestContext` | IP address and trace id for the audit log |
| Api | `Security/Policies` | New policies (chapter 10.7) |

## 2.6.2 Classes added in Stage 3

Explained in [chapter 11](11-hospital-setup.md).

| Layer | Class | Purpose |
| --- | --- | --- |
| Domain | `Scheduling/TimeRange`, `WeeklyHours` | A weekly period; validating and checking weekly hours |
| Domain | `Hospitals/HospitalSettings`, `Holiday`, `DepartmentManager`; `Department` gained hours | Hospital rules, closed days, department managers |
| Domain | `Doctors/Doctor`, `TimeOff`, `TimeOffStatus` | Profiles with schedules; time off and its states |
| Application | `Hospitals/HospitalClock` | Local date and time to instant in a hospital's zone, and back |
| Application | `Setup/HospitalSetupService`, `SetupModels`, `DepartmentAccess` | Settings, holidays, departments, managers; who may run which department |
| Application | `Doctors/DoctorAdminService`, `TimeOffService`, `DoctorDirectoryService` | Profiles and schedules; time off; the public directory and a doctor's own profile |
| Infrastructure | `Persistence/Configurations/SetupConfiguration.cs` | Mappings, jsonb weekly hours with value comparers, concurrency tokens |
| Api | `Endpoints/HospitalSetupEndpoints` | All Stage 3 endpoints |

## 2.6.3 Classes added in Stage 4

Explained in [chapter 12](12-booking.md).

| Layer | Class | Purpose |
| --- | --- | --- |
| Domain | `Appointments/Appointment`, `AppointmentStatus`, `AppointmentSource`, `FeeStatus`, `AppointmentTransitions` | An appointment, its allowed status changes and its own rules |
| Domain | `Scheduling/SlotCalculator`, `Slot`, `Busy` | Free slots as a pure function |
| Application | `Booking/BookingEngine` | Inputs for the calculator, checking a chosen time, the plan's monthly limit, screen models |
| Application | `Booking/PatientBookingService` | Online booking, moving and cancelling for a patient and their family |
| Application | `Booking/DeskService` | The front desk: day list, needs attention, patient search and registration, online access, password reset, booking |
| Application | `Booking/BookingModels` | Requests and answers |
| Infrastructure | `Persistence/Configurations/AppointmentConfiguration` | Mapping and indexes; the migration adds the exclusion constraints |
| Api | `Endpoints/HospitalBookingEndpoints` | All Stage 4 endpoints; `Errors/AppExceptionHandler` maps database refusals to `409` |

## 2.6.4 Classes added in Stage 5

Explained in [chapter 13](13-clinic-day.md).

| Layer | Class | Purpose |
| --- | --- | --- |
| Domain | `Appointment` gained check-in, consultation, completion, no-show, payment and waiver methods; `PaymentMethod` | The clinic day's rules on the appointment itself |
| Application | `Clinic/ClinicDay` | Tokens, receipts, one doctor's day |
| Application | `Clinic/ClinicDeskService`, `Clinic/DoctorDayService`, `Clinic/ClinicModels` | The desk's and the doctor's sides of the day |
| Api | `Endpoints/HospitalClinicEndpoints` | All Stage 5 endpoints; `AppExceptionHandler` maps the one-consultation index to `409 finish_current_first` |

## 2.6.5 Classes added in Stage 6

Explained in [chapter 14](14-visit-record.md).

| Layer | Class | Purpose |
| --- | --- | --- |
| Domain | `Visits/Visit`, `VisitStatus`, `Vitals`, `Diagnosis`, `PrescriptionLine`, `Addendum` | The visit record and its checked parts |
| Domain | `Visits/MedicineAllergyCheck`, `AllergyMatch` | Medicine names against recorded allergy classes |
| Domain | `Common/IClinicalRecord` | Audit entries keep field names, never values; `ValidationException` can carry a specific code |
| Application | `Visits/DoctorVisitService`, `PatientVisitService`, `FollowUpService`, `VisitModels`, `VisitMapping` | Doctors', patients' and the desk's sides |
| Infrastructure | `Persistence/Configurations/VisitConfiguration`; `Auditing/AuditSaveChangesInterceptor` masks clinical records and health details | Mapping and the audit rule |
| Api | `Endpoints/HospitalVisitEndpoints` | All Stage 6 endpoints |

## 2.6.6 Classes added in Stage 7

Explained in [chapter 15](15-reminders-and-messages.md).

| Layer | Class | Purpose |
| --- | --- | --- |
| Domain | `Notifications/Notification`, `MessageChannel`, `NotificationKind`, `NotificationStatus` | An outbox row and its life (retry waits, wiping sensitive bodies) |
| Domain | `HospitalSettings.SendReminders` | The hospital's reminders switch |
| Application | `Notifications/MessageTemplates`, `PatientMessages`, `OutboxService` | The words, queueing, and management's view |
| Infrastructure | `Notifications/NotificationDispatcher`, `NotificationDispatcherHostedService`, `NotificationOptions` | Sending due messages on a timer |
| Infrastructure | `Notifications/IMessageSender`, `SmtpEmailSender`, `LogMessageSender`, `OutboxPasswordResetNotifier` | Channel adapters and reset codes by text |
| Api | `Endpoints/HospitalMessageEndpoints` | The outbox endpoints |

## 2.6.7 Classes added in Stage 8

Explained in [chapter 16](16-dashboards-and-reports.md). No new entity or table.

| Layer | Class | Purpose |
| --- | --- | --- |
| Application | `Reports/ReportModels` | `HospitalReport`, `TodayReport`, `PlatformReport` and their rows |
| Application | `Reports/HospitalReportService` | Period overview, today, CSV export; manager department scope; CSV cell guarding |
| Application | `Reports/PlatformReportService` | Plan usage per hospital, by aggregate queries in system scope; the 80% "near limits" rule |
| Api | `Endpoints/HospitalReportEndpoints`, `PlatformEndpoints` (`/reports/overview`) | The report endpoints; the CSV is returned as a file with a UTF-8 byte order mark |

## 2.6.8 Classes added in Stage 9

Explained in [chapter 17](17-security-hardening.md).

| Layer | Class | Purpose |
| --- | --- | --- |
| Api | `Auth/AuthService` (two-step methods), `Auth/AuthEndpoints`, `Auth/AuthModels` (`TwoStepChallenge`, `LoginResult`, …) | Two-step login, the same in the platform and in hospitals |
| Api | `Security/RateLimits`, `RateLimitOptions` | Rate limit policies and the client address rule |
| Api | `Security/ForwardedHeaders` | Which proxies may name the client |
| Api | `Security/SecurityHeaders` | Headers on every answer |
| Application | `StaffService.ResetTwoStepAsync` | Management turns off a colleague's two-step login |
| Domain | `AuditAction.TwoStepEnabled`, `TwoStepDisabled`, `RecoveryCodesRenewed` | New audit actions |

The middleware order in `Program.cs` is now: forwarded headers, security headers,
HSTS (outside Development), exception handler, routing, authentication, tenant
resolution, authorization, rate limiter.

## 2.7 Adding a feature: the expected shape

For a future feature such as "list departments" (Stage 3):

1. **Domain:** `Department : Entity` with its rules.
2. **Infrastructure:** `DepartmentConfiguration : IEntityTypeConfiguration<Department>`,
   then `dotnet ef migrations add AddDepartments`.
3. **Application:** `IDepartmentService` + `internal sealed DepartmentService`,
   registered in `AddApplication()`; it receives the `DbContext` through an
   interface owned by Application (introduced in Stage 1).
4. **Api:** `DepartmentEndpoints.MapDepartmentEndpoints()`, mapped under `/api/v1`.
5. **Tests:** unit tests for rules, integration tests for the endpoint and permissions.
6. **Docs:** this chapter, the API reference, any new decision record, and the user manual.
