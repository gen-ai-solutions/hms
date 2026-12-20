# 2. Backend services

Every backend project, class and service as of Stage 0, what it does, how it is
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
| 1 | `UseExceptionHandler()` | Unhandled exception → `500` problem details, no exception text |
| 2 | `UseStatusCodePages()` | Empty `4xx`/`5xx` responses get a problem-details body |
| 3 | `MapOpenApi()`, `MapScalarApiReference()` | Development only: `/openapi/v1.json` and `/scalar` |
| 4 | `MapHealthEndpoints()` | `/health/live`, `/health/ready` |
| 5 | `MapGroup("/api/v1").MapSystemEndpoints()` | `/api/v1/system/info` |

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

## 2.6 Adding a feature: the expected shape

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
