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
| Browser journeys | Playwright | `frontend/e2e/*.spec.ts` | The running system in Chromium, at desktop and phone size | Seconds per journey |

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

## 7.2.1 Tests added in Stage 1

| Area | Tests |
| --- | --- |
| Domain (unit) | `PhoneNumberTests` (accepted spellings, invalid input, equality, mobiles only for login, foreign numbers); `HospitalTests` (defaults, slug normalisation and rules, reserved names, name and time zone validation, pause/resume/remove rules, removed is final, plan limits defaults and validation, contact normalisation, local time) |
| Platform auth (integration) | Login and cookie flags; every phone spelling; one generic failure for wrong password, unknown number and junk; endpoints need a login; logout kills the session server-side (a replayed cookie fails); 5 wrong passwords lock the account; temporary password gate and change; password change logs out other devices; parallel logins on one account |
| Platform hospitals (integration) | Create with defaults and normalisation; duplicate slug `409`; invalid and reserved slugs `400`; unknown plan `400`; search, filter and paging; edits and plan limits; pause/resume and the public page; remove (404, hidden, slug kept, final); unknown ids |
| Isolation (integration) | EF filter per hospital; nothing visible without a scope or in the platform scope; another hospital's row cannot be loaded; raw SQL under row-level security; database refuses inserting into another hospital; public departments per hospital; platform session ignored on public pages; every `hospital_id` table has forced row-level security |
| Frontend (Vitest) | Problem parsing and form state; cookie names, paths and Set-Cookie parsing; time-zone formatting, money, phones, placeholders; form field readers |
| Browser (Playwright) | Platform owner adds, pauses and resumes a hospital while a visitor watches its public page; wrong password; logout; unknown hospital page (desktop and phone) |

## 7.2.2 Tests added in Stage 2

| Area | Tests |
| --- | --- |
| Domain and application (unit) | `PatientTests` (age and birthdays, leap days, newborns, date limits, allergies rules, emergency contact, linking records, CNIC formats, email); `PasswordResetCodeTests` (six digits, hash only, single use, expiry, burnt after 5 tries) |
| Sign-up and login (integration) | Sign-up signs in and issues `MRN-000001`; 8 concurrent sign-ups get 1 to 8; numbering per hospital; one account per number per hospital but several hospitals allowed; field errors leave nothing behind; every phone spelling logs in; accounts work only at their own hospital; logout; lockout; paused hospital |
| Password reset (integration) | Code resets and ends old sessions, works once; unknown numbers get the same answer; 5 wrong codes burn it; expiry; 3 per hour and newest only; clears a lockout; weak password does not use up the code |
| Staff (integration) | Temporary password gate; readable, unique temporary passwords; list filters and search; disable logs out and blocks login until enabled; no self-disable or self role change; last management protected; role change logs out; staff roles only, patients not reachable; reset password; duplicate phone; plan staff limit and re-enable; paused hospital gets no new accounts |
| Role access (integration) | Every role (and anonymous, and the platform owner) against every protected area |
| Patient records (integration) | Full profile, CNIC stored encrypted and masked; keep or remove CNIC; field errors; family members; 10-record limit; another patient's record is not found; concurrent edits never silently overwrite |
| Audit (integration) | Logins, failed logins, creation, password change and role change with who did it; no secrets in the log; patient changes with before and after and the CNIC masked; owner cannot update, delete or truncate the log; filters and paging; per-hospital |
| Frontend (Vitest) | Day boundaries in a hospital's time zone; audit detail formatting |
| Browser (Playwright) | Platform owner adds a management account; management's forced first password change; management adds a doctor; the doctor's home and blocked staff screens; patient sign-up from the public page, allergy, family member; audit log; forgotten-password page; a session from one hospital does not open another (desktop and phone) |

Helpers: `HospitalWorld` creates a hospital with a signed-in management user and
adds staff or patients; `HmsApiFactory.ResetCodes` captures reset codes instead
of sending them.

## 7.2.3 Tests added in Stage 3

| Area | Tests |
| --- | --- |
| Domain (unit) | `SchedulingTests`: weekly hours order, split days, touching versus overlapping periods, backwards times, four a day; no hours means no limit; sessions cannot cross a break; doctor profile rules; PMDC numbers in capitals; time off states; ended time off; local times to instants in Karachi and London, including a skipped daylight-saving hour |
| Setup (integration) | Settings defaults and changes; bad settings explained; holidays one per date, not in the past, removable; departments unique, own hours, managers must be manager accounts, closed ones leave the public list; a department with bookable doctors cannot close; hours cannot shrink below sessions (hospital and department); only management changes setup |
| Doctors (integration) | New account and profile, the doctor's own view, public list and search; existing account gets one profile; profile errors leave no account behind; unique PMDC numbers; plan doctor limit; split sessions, overlaps, short sessions, slot longer than a session; sessions inside department hours; managers only their departments, profiles management only; hidden when the account is disabled; role kept while a profile exists |
| Time off (integration) | Request, manager approval, whole days in Karachi time; overlap refused, back-to-back allowed, part days; bad input explained; entered by management is approved and can be cancelled once; managers and doctors limited to their own; no profile yet |
| Frontend (Vitest) | Weekly hours helpers |
| Browser (Playwright) | Management adds a department with hours, a manager assigned to it and a doctor; the manager sets the schedule; the doctor sees it and requests time off; the manager approves; the public page lists the doctor (desktop and phone) |

`HospitalWorld` gained `CreateDepartmentAsync`, `CreateDoctorAsync` and
`SignedInDoctorAsync`.

## 7.2.4 Tests added in Stage 4

| Area | Tests |
| --- | --- |
| Domain (unit) | `SlotCalculatorTests`: stepping through sessions and dropping a partial last slot; only the right weekday, split days; holidays; busy spans remove the slots they touch but not neighbours; the earliest allowed time; a session ending just before midnight; daylight-saving gaps and offsets; the status table; an appointment's own rules |
| Booking (integration) | Slots follow schedule and slot length; a booked slot disappears for everyone; two people racing for one slot never both get it; a patient cannot be in two places at once; family members can be booked, other people's records cannot; one per doctor per day and at most five upcoming; off-grid, too soon, too far and past times refused; holidays and approved time off remove slots, a waiting request does not; doctors not taking bookings offer none; the plan's monthly limit |
| Changes and desk (integration) | Cancelling frees the slot; moving frees the old time; the cut-off stops patients but not the desk; the desk registers, finds (name, phone, MRN) and books for a walk-in, refusing duplicates; approved time off and new holidays are flagged; password reset in person; online access in person, once, on the same record; doctors and patients cannot use the desk |
| Frontend (Vitest) | Reading the patient details form |
| Browser (Playwright) | A patient books, moves and cancels; the desk sees the booking, registers a walk-in, books them and gives them online access (desktop and phone) |

`HospitalWorld` gained `AllDay`, `BookableDoctorAsync`, `SlotsAsync`,
`MyPatientIdAsync` and `BookAsync`.

## 7.2.5 Tests added in Stage 5

| Area | Tests |
| --- | --- |
| Domain (unit) | `ClinicDayTests`: the normal day with times kept; no skipped or repeated steps; undoing a check-in until the doctor calls; no-shows only after the time has ended and not for arrived patients; walk-ins start checked in and cannot be undone; a fee settled once, waived only with a reason |
| Clinic day (integration) | Tokens in arrival order, call next, one at a time, out of turn, queue empty; check-in today only and once, undo, tokens never reused, leaving the queue; payments with receipt numbers, no gaps after a refusal, waivers need a reason, unknown methods refused; walk-ins without taking a slot and one per doctor per day; walk-ins only when the doctor is in (other weekday, time off, holiday); no-shows and the end-of-day sweep; the waiting-room board without names; each side only its own part; six check-ins and four "call next" at once; a patient's token and people ahead |
| Frontend (Vitest) | Today in the hospital's zone; minutes waited |
| Browser (Playwright) | Two walk-ins get tokens 1 and 2; the doctor calls, finishes and calls the next; the waiting-room screen shows the number without names; the desk takes a card payment (desktop and phone) |

`HospitalWorld` gained `BookableSignedInDoctorAsync`, `DeskPatientAsync`,
`Today` and `SetAppointmentTimeAsync`, which moves an appointment's time in the
database (in the system scope) to reach "the time has ended" without a fake
clock. Tests that need today's slots skip themselves close to midnight in
Karachi, when there are none left.

## 7.2.6 Tests added in Stage 6

| Area | Tests |
| --- | --- |
| Domain (unit) | `VisitTests`: vitals ranges, both blood-pressure numbers, BMI; ICD-10 shapes good and bad; prescription lines; draft, sign, addendum and no edits after signing; no empty signing; follow-up dates; allergy matches by class and brand |
| Visit record (integration) | Write, sign and the patient's summary without notes; drafts hidden from patients; signed visits change only by addendum; writing only after the patient is called and only by their doctor; the allergy warning and a kept override reason; field-by-field errors; the treating doctor's history across doctors, others' drafts hidden, views logged; management and managers locked out and the audit log free of clinical text and allergies; still to sign; follow-ups for the desk without the note, booked when the patient books; family visits visible to the account holder only |
| Frontend (Vitest) | Reading the visit form: numbers with a comma, blank rows, partial lines, broken input, round trip |
| Browser (Playwright) | Walk-in, call, write and sign the visit; the patient reads the summary without the notes; the desk sees the follow-up (desktop and phone) |

## 7.2.7 Tests added in Stage 7

| Area | Tests |
| --- | --- |
| Domain (unit) | `NotificationTests`: send-now for past times; waits of 1, 2, 4, 8 minutes then failed; send again; sensitive bodies wiped when sent, cancelled or given up, and never resent; only pending messages cancelled |
| Messages (integration) | A booking's confirmation now and reminders at 24 and 2 hours, by text without email, with no reason for the visit; cancelling stops reminders and says so; moving replaces reminders; reminders off for the hospital; no late reminders for a booking close to its time; checking in cancels reminders; email when there is an address; failures retried and given up, then sent again by management, managers kept out; reset codes by text, never shown and wiped once sent; a signed visit's message without clinical content and the follow-up reminder skipped once booked |
| Browser (Playwright) | A booking's confirmation shows in the outbox and becomes sent; the 24-hour reminder waits; reminders are turned off in setup (desktop and phone) |

## 7.2.8 Tests added in Stage 8

| Area | Tests |
| --- | --- |
| Application (unit) | `ReportRulesTests`: CSV cells quoted and guarded against formulas; usage share; the 80% near-limit rule for each limit and for no limit |
| Reports (integration) | A real clinic day checked against every total, rate, average and fee; today's view; a manager's department scope and `not_your_department`; period validation and empty periods; the CSV rows and its audit entry; the platform owner's usage, near limits, and no patient names; who may open each report (`RoleAccessTests`) |
| Frontend (Vitest) | `formatPercent` |
| Browser (Playwright) | A paid walk-in on today's view and the period report; CSV download; a backwards period explained; the platform dashboard (desktop and phone) |

## 7.2.9 Tests added in Stage 9

| Area | Tests |
| --- | --- |
| Two-step login (integration) | `TwoStepLoginTests`: 7 tests (chapter 17.5), with codes from the test authenticator `Totp` |
| Limits and headers (integration) | `RateLimitTests`: limits, `Retry-After`, trusted and untrusted `X-Forwarded-For`, unattributed traffic, health checks, headers. A startup filter sets each request's address, because the in-memory test server has no network |
| Browser (Playwright) | `two-step.spec.ts`, with `e2e/totp.ts` (desktop and phone) |
| Restore drill (manual) | `ops/backup/backup.sh` and `restore.sh` against the local database, counts compared (chapter 18.2) |

Integration tests run with `RateLimiting:Enabled=false`; only `RateLimitTests`
turns limits on, in its own copy of the API.

`HmsApiFactory.Messages` (`CapturedMessages`) replaces the email and SMS senders
and can be told to fail for a recipient; the dispatcher loop is off in tests, which
call `INotificationDispatcher.DispatchDueAsync(asOf)` with the time they need.

## 7.3 How the integration tests work

```
xUnit run
 └─ ApiFixture (once per run, collection "API")
     ├─ PostgresDatabase      postgres:17-alpine via Testcontainers; creates role hms_app
     └─ HmsApiFactory         the real API in memory, environment "Testing"
          - ConnectionStrings:Hms           = hms_app (row-level security applies)
          - ConnectionStrings:HmsMigrations = owner (runs migrations)
          - Platform:Owner:*                = a test platform owner
 each test
  ├─ api.NewClient()          its own cookie jar (one browser)
  ├─ api.PlatformOwnerAsync() a client already logged in as the platform owner
  └─ api.InScopeAsync(...)    work directly with the database in a chosen scope
```

- Tests never share data: each creates hospitals with unique address names
  (`ApiFixture.UniqueSlug`), which is also a constant check that isolation holds.
- Tests that need a broken database create their own factory pointing at a port
  with nothing listening, with migrations and seeding off.
- Tests run under **Microsoft.Testing.Platform** (set in `global.json`), which
  `dotnet test` on the .NET 10 SDK requires for xUnit v3.
- Docker must be running. Testcontainers starts and removes its containers
  automatically.

## 7.3.1 Running the browser journeys

They need the whole system running (for example `docker compose up --build`),
then:

```bash
cd frontend
npx playwright install chromium   # once
npx playwright test               # E2E_BASE_URL defaults to http://localhost:3000
```

If browsers cannot be installed on your machine, use Playwright's image instead:

```bash
docker run --rm --network host -v "$PWD":/work -w /work \
  mcr.microsoft.com/playwright:v1.66.1-noble npx playwright test
```

The journeys log in as the platform owner from `.env` (`E2E_PLATFORM_PHONE` and
`E2E_PLATFORM_PASSWORD` override it). They create hospitals with unique names, so
they can run repeatedly against the same database.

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
| **System tests** (after both pass) | `docker compose up --build` → wait for `/health/ready` → check `/api/v1/system/info` through the web app → home page says "Connected" → install Chromium and run the Playwright journeys against the stack → keep the Playwright report and print logs on failure → `docker compose down --volumes` | The system does not start, the parts cannot reach each other, or a journey fails |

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
