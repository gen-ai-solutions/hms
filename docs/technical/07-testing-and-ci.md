# 7. Testing and CI

Decision: [ADR-0014 testing strategy](../decisions/0014-testing-strategy.md),
[ADR-0015 Docker Compose and GitHub Actions](../decisions/0015-docker-compose-and-github-actions.md).

## 7.1 Test layers

| Layer | Tool | Project / folder | Runs against | Speed |
| --- | --- | --- | --- | --- |
| Backend unit | xUnit v3 | `backend/tests/Hms.UnitTests` | Plain C# objects | Milliseconds |
| Backend integration | xUnit v3, `WebApplicationFactory`, Testcontainers | `backend/tests/Hms.IntegrationTests` | The real API in memory + a real PostgreSQL 17 in Docker | Seconds |
| Frontend unit and component | Vitest, Testing Library, jsdom | `frontend/src/**/*.test.ts(x)` | Functions and components in a simulated browser | Milliseconds |
| Whole system smoke | Docker Compose + curl | CI job `docker-smoke` | All three containers | About a minute |
| Browser journeys | Playwright | Added in Stage 2 | The running app in a real browser | Seconds per journey |

## 7.2 Tests in Stage 0

### Backend unit tests (6)

| Test | Proves |
| --- | --- |
| `EntityTests.New_entity_gets_a_version_7_id` | New ids are non-empty v7 GUIDs |
| `EntityTests.Ids_created_later_sort_after_earlier_ones` | Ids are time-ordered |
| `EntityTests.Entities_with_same_type_and_id_are_equal` | Identity equality |
| `EntityTests.Entities_of_different_types_are_never_equal_even_with_same_id` | Type is part of identity |
| `EntityTests.Empty_id_is_rejected` | No entity without an id |
| `SystemInfoServiceTests.Returns_metadata_and_the_clock_time` | Use case returns metadata and the injected clock's time |

### Backend integration tests (8)

| Test | Proves |
| --- | --- |
| `HealthEndpointTests.Live_is_healthy_and_runs_no_dependency_checks` | Liveness is independent of dependencies |
| `HealthEndpointTests.Ready_is_healthy_when_the_database_is_reachable` | Readiness checks the database |
| `HealthEndpointTests.Ready_returns_503_when_the_database_is_unreachable` | Readiness fails correctly; liveness stays up |
| `SystemEndpointTests.Info_returns_name_version_and_current_utc_time` | The info endpoint's contract |
| `SystemEndpointTests.Unknown_route_returns_problem_details_404` | Errors use problem details |
| `SystemEndpointTests.OpenApi_document_is_not_published_outside_development` | The API description is hidden outside Development |
| `MigrationTests.Startup_applies_every_migration` | A fresh database migrates on start |
| `MigrationTests.Model_has_no_changes_missing_from_migrations` | Nobody forgot a migration |

### Frontend tests (11)

| File | Proves |
| --- | --- |
| `i18n/config.test.ts` (4) | English is default and left-to-right; Urdu is right-to-left and not yet enabled; only declared locales are accepted; missing catalogs fall back to English |
| `lib/system-status.test.ts` (4) | Online with a healthy database; unhealthy database on `503`; offline instead of throwing when unreachable; offline when the info endpoint fails |
| `components/SystemStatusCard.test.tsx` (3) | Loading, online and offline states |

## 7.3 How the integration tests work

```
xUnit run
 └─ PostgresFixture (once per run)        starts postgres:17-alpine in Docker (Testcontainers)
     └─ each test
         └─ HmsApiFactory                  starts the real API in memory
              - environment "Testing"
              - ConnectionStrings:Hms = the container
              - Database:ApplyMigrationsOnStartup = true
            └─ HttpClient                  calls endpoints exactly as a client would
```

- `PostgresFixture` implements `IAsyncLifetime`; `PostgresTestGroup` is an xUnit
  collection definition so every test class in the group shares one container.
- Tests that need a broken database create a factory pointing at a port with
  nothing listening, with migrations off.
- Tests run under **Microsoft.Testing.Platform** (set in `global.json`), which
  `dotnet test` on the .NET 10 SDK requires for xUnit v3.
- Docker must be running. Testcontainers starts and removes its containers
  automatically.

## 7.4 Running tests locally

```bash
# All backend tests
dotnet test --solution Hms.slnx

# One project
dotnet test --project backend/tests/Hms.UnitTests

# Filter by test name (xUnit v3 / Microsoft.Testing.Platform)
dotnet test --project backend/tests/Hms.IntegrationTests --filter-method "*Ready*"

# Frontend
cd frontend
npm test
npm run test:watch
```

## 7.5 Continuous integration

`.github/workflows/ci.yml` runs on every push to `main` and every pull request.
A newer push to the same branch cancels the older run. The workflow has
read-only repository permissions.

| Job | Steps | Fails when |
| --- | --- | --- |
| **Backend** | Set up .NET from `global.json` → restore → build Release (warnings are errors) → `dotnet format --verify-no-changes` → `dotnet test` | Any compiler or analyzer warning, any formatting difference, any failed test |
| **Frontend** | Set up Node from `.nvmrc` (npm cache) → `npm ci` → lint → typecheck → test → build | Lint error, type error, failed test, failed build |
| **Docker Compose smoke test** (after both pass) | `docker compose up --build` → wait for `/health/ready` → check `/api/v1/system/info` through the web app → check the home page says "Connected" → print logs on failure → `docker compose down --volumes` | The system does not start or the parts cannot reach each other |

Stage 0's success criterion from the plan is "health check passes; CI is green
on a clean checkout", and these three jobs are that check.

### Recommended branch protection

In GitHub, Settings → Branches → add a rule for `main`: require a pull request,
and require the three CI checks to pass before merging. (A repository admin sets
this; it is not part of the code.)

## 7.6 Rules for new tests

- Every stage adds tests for what it adds; the plan lists the key test per stage.
- Use made-up data only.
- Prefer integration tests through the HTTP API for permissions and hospital
  isolation, because that is where a mistake would leak data.
- Name tests as sentences: `Doctor_cannot_open_another_doctors_patient`.
