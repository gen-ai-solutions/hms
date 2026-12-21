# 8. Local development

## 8.1 Prerequisites

| Tool | Version | Needed for |
| --- | --- | --- |
| Docker with Compose | recent | Everything (database, integration tests, full stack) |
| .NET SDK | 10.0 | Running or debugging the API outside Docker, backend tests |
| Node.js | 24 (22 works) | Running the web app outside Docker, frontend tests |
| An editor | VS Code, Visual Studio 2026 or Rider | — |

## 8.2 Ways to run

| Goal | Command | Notes |
| --- | --- | --- |
| Everything in containers | `docker compose up --build` | Closest to production; rebuild after code changes |
| Database only | `docker compose up db` | Then run API and web app natively (below) |
| API natively | `dotnet run --project backend/src/Hms.Api` | `http://localhost:5080`, Development environment, migrations on start |
| API with hot reload | `dotnet watch --project backend/src/Hms.Api` | Restarts on code changes |
| Web app natively | `cd frontend && npm install && npm run dev` | `http://localhost:3000`, expects the API at `http://localhost:5080` |

## 8.3 Ports

| Service | Host port | Inside Docker | Change with |
| --- | --- | --- | --- |
| Web app | 3000 | `web:3000` | `WEB_PORT` in `.env` |
| API | 5080 | `api:8080` | `API_PORT` in `.env` |
| PostgreSQL | 5432 | `db:5432` | `POSTGRES_PORT` in `.env` |
| Mailpit (email catcher, Stage 7) | 8025 (web page) | `mailpit:1025` (SMTP) | `MAILPIT_UI_PORT` in `.env` |

If you change `POSTGRES_PORT` and run the API natively, also change the
connection string in `appsettings.Development.json` or set
`ConnectionStrings__Hms` in your environment.

## 8.3.1 Logging in locally

| Area | Address | Phone | Password |
| --- | --- | --- | --- |
| Platform owner | http://localhost:3000/platform/login | `0300 0000000` | `platform-dev-only-2026` |

These come from `appsettings.Development.json` / `docker-compose.yml`
(`PLATFORM_OWNER_PHONE`, `PLATFORM_OWNER_PASSWORD` in `.env`) and exist only on
your machine.

## 8.3.2 Database roles

The database container creates two roles the first time its volume is created:
`hms` (owner, runs migrations) and `hms_app` (what the API uses, so row-level
security applies). **If your local database was created before Stage 1, reset it
once:** `docker compose down --volumes`.

## 8.4 Useful addresses (Development)

- http://localhost:3000 — home screen with system status
- http://localhost:5080/scalar — API reference, try endpoints from the browser
- http://localhost:5080/openapi/v1.json — OpenAPI document
- http://localhost:5080/health/ready — readiness
- http://localhost:8025 — every email the API sent (Docker Compose). Running the
  API natively, emails and texts go to its log unless you start Mailpit
  (`docker compose up mailpit -d`) and set `Notifications__Email__Provider=Smtp`.

## 8.5 Common tasks

```bash
# Format backend code (CI checks this)
dotnet format Hms.slnx

# Add a database migration
dotnet tool restore
dotnet ef migrations add <Name> --project backend/src/Hms.Infrastructure \
  --startup-project backend/src/Hms.Api --output-dir Persistence/Migrations

# Open a SQL shell on the local database
docker compose exec db psql -U hms -d hms

# Start over with an empty local database
docker compose down --volumes
docker compose up --build

# See container logs
docker compose logs -f api

# Fill the local system with a made-up demo hospital (API running)
node ops/demo/seed-demo.mjs

# Back up and restore the local database (see chapter 18)
HMS_DB_CONTAINER=hms-db-1 ops/backup/backup.sh ./backups
```

Locally the web app does not set `TRUST_PROXY`, so the API applies no per-address
rate limit to it (everyone shares the web app's address); per-account lockout still
applies. Two-step login can be tried with any authenticator app.

## 8.6 Troubleshooting

| Symptom | Likely cause | Fix |
| --- | --- | --- |
| Home page says API "Not reachable" | API not running, or `API_BASE_URL` wrong | Start the API; check `curl localhost:5080/health/live` |
| Database "Not healthy" | PostgreSQL not running or wrong password | `docker compose up db`; check the connection string |
| `port is already allocated` | Something else uses 3000, 5080 or 5432 | Stop it, or change the port in `.env` |
| Integration tests fail with a Docker error | Docker is not running | Start Docker Desktop / the Docker service |
| `Testing with VSTest target is no longer supported` | Old .NET SDK or `global.json` changed | Use the .NET 10 SDK; keep the `test.runner` setting in `global.json` |
| API fails on start with a migration error | Local database has a schema from another branch | `docker compose down --volumes` and start again |
| API fails on start: `password authentication failed for user "hms_app"` | The database volume predates Stage 1, so the role was never created | `docker compose down --volumes` |
| "Someone else changed this record at the same time" | Two people edited the same record; the second save was refused | Reload the page and make the change again |
| Web app shows old API address after changing `API_BASE_URL` | Forwarding rules are fixed at build time | Rebuild: `docker compose build web` |

## 8.7 Data

Use only made-up data locally. `node ops/demo/seed-demo.mjs` creates a demo
hospital with departments, doctors, patients and bookings ([chapter 18.8](18-operations-and-go-live.md#188-demo-data)).
Data you create in the local database stays only on your machine.
