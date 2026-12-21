# HMS: AI powered digital hospital management system

HMS is a multi-hospital (SaaS) platform. Many hospitals share one system and
each one works in its own private space: patients book online, the front desk
runs the clinic day, doctors record visits, and each hospital's management sees
how it is doing. AI features (medication safety checks, Urdu voice intake,
dictation, WhatsApp follow-up) plug in later without a redesign.

The system is built in small stages, each reviewed as one pull request.

| Stage | What it adds | Status |
| --- | --- | --- |
| 0. Project setup | Repository, .NET API and Next.js shells, database, one-command start, CI, docs | Done |
| 1. Platform and hospitals | Platform owner login, hospitals, hospital isolation | Done |
| 2. Accounts and logins | Sign-up, staff accounts, roles, password reset, patient and family records, audit log | Done |
| 3. Hospital setup | Hours, holidays, departments and managers, doctors, schedules, time off, fees | Done |
| 4. Booking | Find a doctor, free slots, book, cancel, reschedule, front desk, no double booking | Done |
| 5. The clinic day | Check-in, token queue in arrival order, doctor's day, walk-ins, fees, no-shows, waiting-room screen | Done |
| 6. Visit record | Vitals, notes, diagnoses, prescription with allergy check, signing and addenda, history, patient summaries, follow-ups | Done |
| 7. Reminders and messages | Confirmations, reminders, notices and reset codes through an outbox; email (Mailpit locally) and text adapters | Done |
| 8. Dashboards and reports | Today's view and the week ahead, period reports by doctor, department and day, fees, CSV export, platform usage against plans | Done |
| 9. Hardening and go-live prep | Two-step login, rate limits, security headers, backups and restore drills, demo data, go-live checklist with hosting and SMS options | **Done in this branch** |

## Tech stack

| Layer | Choice |
| --- | --- |
| Backend API | C# on .NET 10 (LTS), ASP.NET Core minimal APIs |
| Data access | Entity Framework Core 10 with Npgsql |
| Database | PostgreSQL 17 |
| Frontend | Next.js 16 (React 19, TypeScript), Tailwind CSS 4 |
| Tests | xUnit v3 + Testcontainers (real PostgreSQL), Vitest + Testing Library |
| Running it | Docker Compose locally, GitHub Actions for CI |

Why each of these was chosen is recorded in [docs/decisions](docs/decisions/README.md).

## Repository layout

```
hms/
├── backend/
│   ├── src/
│   │   ├── Hms.Domain/           business concepts and rules (no dependencies)
│   │   ├── Hms.Application/      use cases
│   │   ├── Hms.Infrastructure/   PostgreSQL (EF Core), migrations, health checks
│   │   └── Hms.Api/              HTTP endpoints and app startup
│   ├── tests/
│   │   ├── Hms.UnitTests/
│   │   └── Hms.IntegrationTests/ real API + real PostgreSQL in Docker
│   └── Dockerfile
├── frontend/                     Next.js app (screens for every role)
├── ops/
│   ├── postgres/init/            database roles for a fresh database
│   ├── backup/                   backup.sh and restore.sh (pg_dump)
│   └── demo/                     seed-demo.mjs: a made-up demo hospital
├── docs/
│   ├── technical/                how everything works
│   ├── decisions/                why it was built this way (ADRs)
│   └── user-manual/              how to use it, per role
├── .github/workflows/ci.yml      tests on every push and pull request
├── docker-compose.yml            one-command local start
├── Hms.slnx                      .NET solution
└── global.json, Directory.*.props  shared .NET settings
```

## Quick start (Docker only)

You need [Docker](https://docs.docker.com/get-docker/) with Compose.

```bash
git clone https://github.com/gen-ai-solutions/hms.git
cd hms
docker compose up --build
```

Then open:

| What | Address |
| --- | --- |
| Web app | http://localhost:3000 |
| API | http://localhost:5080 |
| API reference (Scalar) | http://localhost:5080/scalar |
| OpenAPI document | http://localhost:5080/openapi/v1.json |
| Readiness check | http://localhost:5080/health/ready |
| Emails the system sent (Mailpit) | http://localhost:8025 |
| PostgreSQL | `localhost:5432`, database `hms`, user `hms`, password `hms_local_dev` |

Local logins (development only):

| Area | Address | Phone | Password |
| --- | --- | --- | --- |
| Platform owner | http://localhost:3000/platform/login | `0300 0000000` | `platform-dev-only-2026` |

To try every role with made-up data, run `node ops/demo/seed-demo.mjs` while the
app is running; it creates a demo hospital and prints its logins.

If your local database was created before Stage 1, reset it once with
`docker compose down --volumes` (Stage 1 adds a database role on first start).

The home page shows a **System status** card. "Connected" and "Healthy" mean the
web app, API and database are all talking to each other.

Stop with `Ctrl+C`, or `docker compose down`. Add `--volumes` to also delete the
local database.

To change ports or the local database password, copy `.env.example` to `.env`
and edit it. These are local development values only.

## Developing without containers for the app

Run only the database in Docker and the API and web app on your machine, for
fast reloads and debugging.

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0),
[Node.js 24](https://nodejs.org/) (22 also works), Docker.

```bash
# 1. Database
docker compose up db

# 2. API (new terminal) - http://localhost:5080, applies migrations on start
dotnet run --project backend/src/Hms.Api

# 3. Web app (new terminal) - http://localhost:3000
cd frontend
npm install
npm run dev
```

## Running the tests

```bash
# Backend: unit tests and integration tests (integration tests need Docker running)
dotnet test --solution Hms.slnx

# Frontend
cd frontend
npm test            # Vitest
npm run lint
npm run typecheck

# Browser journeys (needs the system running, e.g. docker compose up)
npx playwright test
```

CI runs the same checks on every pull request, plus a smoke test that starts the
whole Docker Compose stack. Details: [docs/technical/07-testing-and-ci.md](docs/technical/07-testing-and-ci.md).

## Documentation

| Document | Read it to learn |
| --- | --- |
| [Technical documentation](docs/technical/README.md) | How every service, endpoint and pattern works |
| [Design decisions](docs/decisions/README.md) | Why each technology, pattern and structure was chosen |
| [User manual](docs/user-manual/README.md) | How each role uses the system |
| [Operations and go-live](docs/technical/18-operations-and-go-live.md) | Backups, restores, production settings, monitoring, hosting and SMS options, the go-live checklist |

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). The most important rule:

> **Every stage updates all three documents** (technical documentation, design
> decisions and user manual) in the same pull request as the code. A stage is
> not done until its docs describe what it added.

## Data protection

This system will hold patient health records. Never put real patient data in a
development or test environment; all development and tests use made-up data.
