# 1. Architecture

## 1.1 The system at a glance

HMS runs as three parts. In development all three start with `docker compose up`.

```
 Browser (patient, doctor, manager, management, platform owner)
    │  HTTPS, one origin (the web app)
    ▼
┌──────────────────────────┐   /api/*, /health/*  ┌──────────────────────────┐
│ Web app (Next.js 16)      │ ───────────────────▶ │ API (ASP.NET Core, .NET 10)│
│ - renders screens         │   forwarded          │ - business rules           │
│ - server-side rendering   │                      │ - permissions (later)      │
│ - port 3000               │ ◀─────────────────── │ - port 8080 (5080 locally) │
└──────────────────────────┘     JSON              └─────────────┬────────────┘
                                                                 │ EF Core / Npgsql
                                                                 ▼
                                                   ┌──────────────────────────┐
                                                   │ PostgreSQL 17             │
                                                   │ - all hospital data       │
                                                   │ - port 5432               │
                                                   └──────────────────────────┘
```

| Part | Technology | Responsibility | Runs as |
| --- | --- | --- | --- |
| Web app | Next.js 16, React 19, TypeScript, Tailwind CSS 4 | Every screen for every role; forwards API calls from the browser to the API | `frontend/`, Docker image `web` |
| API | C# on .NET 10, ASP.NET Core minimal APIs | All business rules, permission checks, data access, background jobs (later) | `backend/src/Hms.Api`, Docker image `api` |
| Database | PostgreSQL 17 | The single source of truth for all data | `postgres:17-alpine` image |

Later stages add, without changing this shape: a message outbox in the same
PostgreSQL with a dispatcher inside the API, and email and text channels behind
adapters (Stage 7, [chapter 15](15-reminders-and-messages.md)); Mailpit catches
email locally; reports are computed on request from appointments (Stage 8,
[chapter 16](16-dashboards-and-reports.md)); two-step login, rate limits and
security headers (Stage 9, [chapter 17](17-security-hardening.md)); AI features are called from the API (after Stage 6).

Decisions: [ADR-0002 single repository](../decisions/0002-single-repository.md),
[ADR-0003 .NET 10](../decisions/0003-dotnet-10-lts.md),
[ADR-0006 PostgreSQL and EF Core](../decisions/0006-postgresql-and-ef-core.md),
[ADR-0011 Next.js](../decisions/0011-nextjs-app-router.md).

## 1.2 One origin for the browser

The browser only ever talks to the web app's address. The web app forwards
(`rewrites`) any request under `/api/` or `/health/` to the API. So:

- there is no cross-origin (CORS) configuration to get wrong;
- the login cookie added in Stage 2 is first-party and can be `HttpOnly`,
  `Secure` and `SameSite=Strict`;
- the API does not need to be reachable from the internet directly, only from
  the web app.

Server-side code in the web app (for example the status card) calls the API
directly at `API_BASE_URL` instead of going through the forwarder.

Decision: [ADR-0012 single origin](../decisions/0012-single-origin-via-rewrites.md).

## 1.3 Backend layers

The API is one deployable application split into four projects. References only
point inward, so business rules never depend on web or database details.

```
            ┌─────────────────┐
            │     Hms.Api     │  HTTP endpoints, middleware, startup wiring
            └───┬─────────┬───┘
                │         │
                ▼         ▼
┌─────────────────────┐  ┌──────────────────────┐
│ Hms.Infrastructure  │─▶│   Hms.Application    │  use cases, interfaces
│ EF Core, PostgreSQL │  └──────────┬───────────┘
│ health checks       │             │
└─────────────────────┘             ▼
                         ┌──────────────────────┐
                         │      Hms.Domain      │  entities, business rules
                         └──────────────────────┘
```

| Project | May reference | Must not reference | Holds |
| --- | --- | --- | --- |
| `Hms.Domain` | nothing | everything else | Entities and business rules, such as the appointment status rules (Stage 5) |
| `Hms.Application` | Domain, DI abstractions | ASP.NET Core, EF Core | Use cases ("book an appointment"), interfaces for outside services |
| `Hms.Infrastructure` | Application, EF Core, Npgsql | Api | Database access, migrations, health checks, later email and jobs |
| `Hms.Api` | Application, Infrastructure | (top of the graph) | Endpoints, middleware pipeline, configuration, startup |

Each layer exposes one registration method (`AddApplication()`,
`AddInfrastructure()`), so `Program.cs` stays short and a layer's internals can
change without touching the host.

Decision: [ADR-0004 layered architecture](../decisions/0004-layered-architecture.md).

## 1.4 How a request flows

Example: `GET /api/v1/system/info`.

1. Kestrel (the ASP.NET Core web server) receives the request.
2. Middleware runs in order (see [§2.4.1](02-backend.md#241-programcs-the-startup-and-middleware-pipeline)):
   exception handler → status-code pages → routing.
3. The route matches the endpoint registered in `SystemEndpoints`. ASP.NET Core
   resolves `ISystemInfoService` from dependency injection (a new instance per
   request, because it is registered as *scoped*).
4. The endpoint calls the use case, which reads the clock and build metadata.
5. The endpoint returns `TypedResults.Ok(...)`, serialized to camelCase JSON.

If anything throws, the exception handler turns it into a `500` problem-details
response without leaking the exception text.

## 1.5 Multi-hospital (tenant) model

Every hospital is a *tenant*. Since Stage 1:

- every table except `hospitals` has a `hospital_id` column;
- the API takes the hospital from the URL (`/api/v1/h/{hospital}/...`; the web
  app uses `/{hospital}/...`, and subdomains will map onto this at go-live,
  [ADR-0020](../decisions/0020-hospital-addresses-and-routing.md));
- EF Core adds `WHERE hospital_id = @current` to every query, and refuses writes
  into another hospital;
- PostgreSQL row-level security enforces the same rule a second time for the
  restricted `hms_app` role the API uses;
- tests create two hospitals and prove neither can read the other's data, even
  with raw SQL.

The whole mechanism is in [chapter 9](09-tenancy-identity-and-sessions.md).

## 1.6 Configuration

ASP.NET Core reads configuration in this order, later sources winning:

1. `appsettings.json`
2. `appsettings.{Environment}.json` (for example `appsettings.Development.json`)
3. User secrets (Development only)
4. Environment variables (`__` separates levels, e.g. `ConnectionStrings__Hms`)
5. Command-line arguments

| Key | Purpose | Default | Set where |
| --- | --- | --- | --- |
| `ConnectionStrings:Hms` | PostgreSQL connection for the API, as the restricted `hms_app` role | empty (Development: local Docker database) | Environment variable in Docker and hosting |
| `ConnectionStrings:HmsMigrations` | Connection used only for migrations, as the schema owner | falls back to `Hms` | Environment variable |
| `Platform:Owner:Phone`, `:Password`, `:FullName`, `:MustChangePassword` | First platform owner, created at startup if none exists | not set (Development: a local-only account) | Environment variables or a secret store |
| `Database:ApplyMigrationsOnStartup` | Apply pending migrations as the API starts | `false` (Development: `true`) | `appsettings.Development.json`, Compose |
| `ASPNETCORE_ENVIRONMENT` | `Development`, `Testing`, `Production` | `Production` | launch profile, Compose |
| `ASPNETCORE_HTTP_PORTS` | Port the API listens on | `8080` in the Docker image | Dockerfile |

Frontend settings:

| Variable | Purpose | Default |
| --- | --- | --- |
| `API_BASE_URL` | Where the web app's server reaches the API. Also baked into the forwarding rules at build time. | `http://localhost:5080` (Compose: `http://api:8080`) |
| `PORT`, `HOSTNAME` | Where the web server listens (Docker image) | `3000`, `0.0.0.0` |

Secrets never go in `appsettings*.json` except the local-only development
database password, which exists only for the throwaway Docker database.

## 1.7 Environments

| Environment | Used for | Differences |
| --- | --- | --- |
| `Development` | Your machine and Docker Compose | OpenAPI document and Scalar reference are published; plain-text logs; migrations on start |
| `Testing` | Integration tests | Same as Production apart from the test database; OpenAPI hidden |
| `Production` | Hosted copies (from Stage 9) | JSON logs; no API reference; migrations run as a separate deployment step |

## 1.8 Logging

- Built-in `Microsoft.Extensions.Logging`.
- Development: readable console output.
- Every other environment: one JSON object per line (`AddJsonConsole`), so a log
  service can search by field.
- EF Core SQL commands are logged only at `Warning` and above, so queries with
  patient data do not end up in logs by default.
- Log messages use compile-time generated `LoggerMessage` methods
  (see `DatabaseMigrationHostedService`) for speed and consistent structure.

## 1.9 Errors

All error responses use the problem-details format (RFC 9457) with content type
`application/problem+json`:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Not Found",
  "status": 404,
  "traceId": "00-2d85f11b...-01"
}
```

- `AddProblemDetails()` + `UseExceptionHandler()` turn unhandled exceptions into
  a `500` problem response without exception text.
- `UseStatusCodePages()` gives empty error responses (like an unknown route's
  `404`) the same shape.
- `traceId` lets a support request be matched to the server log entry.

Decision: [ADR-0009 problem details](../decisions/0009-problem-details-errors.md).

## 1.10 Time

- The server stores and exchanges every time in UTC (`DateTimeOffset` with
  offset `+00:00`).
- Screens convert to the hospital's time zone (Asia/Karachi by default; each
  hospital gets a time zone setting in Stage 1).
- Code reads the clock only through `TimeProvider`, never `DateTime.UtcNow`,
  so tests can freeze or move time (needed for slots and reminders).

## 1.11 Security baseline (Stage 0)

| Measure | Where |
| --- | --- |
| Containers run as non-root users | `backend/Dockerfile` (`$APP_UID`), `frontend/Dockerfile` (`node`) |
| No exception details in error or health responses | problem details, `HealthResponseWriter` |
| API reference only in Development | `Program.cs` |
| `X-Powered-By` header removed from the web app | `next.config.ts` (`poweredByHeader: false`) |
| Search engines told not to index | `frontend/public/robots.txt` |
| No real data in development | README, CONTRIBUTING |

Since Stage 1: hospital isolation with two locks, phone-and-password login with
lockout, server-side sessions with idle and absolute limits, HttpOnly session
cookies scoped per area, temporary-password gate, server-side authorization on
every endpoint, and a database role without superuser rights for the API
(chapter 9). Audit logging arrives in Stage 2; HTTPS, rate limits and two-step
login in Stage 9.
