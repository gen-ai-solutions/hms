# Design decisions

This folder answers "why is it built this way?". Each significant choice (a
technology, a library, a pattern, a structure or a trade-off) gets one short
**architecture decision record (ADR)**: the situation, the options considered,
what was chosen, and what that means for us.

How the choices work in practice is in the [technical documentation](../technical/README.md).

## Rules

- One decision per record, numbered in order (`NNNN-short-title.md`).
- Records are not rewritten after they are accepted. When a decision changes,
  add a new record and mark the old one **Superseded by ADR-NNNN**.
- Every stage adds records for the decisions it makes ([CONTRIBUTING.md](../../CONTRIBUTING.md)).
- Start from [the template](0000-template.md).

## Index

| # | Decision | Status | Stage |
| --- | --- | --- | --- |
| [0001](0001-record-decisions.md) | Record design decisions as ADRs in the repository | Accepted | 0 |
| [0002](0002-single-repository.md) | Keep backend and frontend in one repository | Accepted | 0 |
| [0003](0003-dotnet-10-lts.md) | C# on .NET 10 LTS with ASP.NET Core for the backend | Accepted | 0 |
| [0004](0004-layered-architecture.md) | Layered architecture in a modular monolith | Accepted (data access replaced by 0018) | 0 |
| [0005](0005-minimal-apis.md) | Minimal APIs with feature endpoint modules | Accepted | 0 |
| [0006](0006-postgresql-and-ef-core.md) | PostgreSQL 17 with EF Core, snake_case, no generic repository | Accepted | 0 |
| [0007](0007-version-7-guid-ids.md) | Version 7 GUIDs for ids | Accepted | 0 |
| [0008](0008-migrations-on-startup-for-development.md) | Apply migrations on startup only in development | Accepted | 0 |
| [0009](0009-problem-details-errors.md) | Problem details (RFC 9457) for every API error | Accepted | 0 |
| [0010](0010-health-probes.md) | Separate liveness and readiness health checks | Accepted | 0 |
| [0011](0011-nextjs-app-router.md) | Next.js 16 App Router with Cache Components for the screens | Accepted (Cache Components replaced by 0019) | 0 |
| [0012](0012-single-origin-via-rewrites.md) | One origin for the browser, API calls forwarded by the web app | Accepted | 0 |
| [0013](0013-i18n-ready-from-day-one.md) | Build for Urdu and right-to-left from day one | Accepted | 0 |
| [0014](0014-testing-strategy.md) | Testing strategy: real database in tests, Vitest, Playwright later | Accepted | 0 |
| [0015](0015-docker-compose-and-github-actions.md) | Docker Compose locally and GitHub Actions for CI | Accepted | 0 |
| [0016](0016-strict-builds-and-central-packages.md) | Strict builds and central package management | Accepted | 0 |
| [0017](0017-docs-in-repository.md) | Documentation as Markdown in the repository, updated every stage | Accepted | 0 |
| [0018](0018-application-uses-ef-core.md) | Use cases query through EF Core directly | Accepted (replaces part of 0004) | 1 |
| [0019](0019-cache-components-off.md) | Turn off Next.js Cache Components | Accepted (replaces part of 0011) | 1 |
| [0020](0020-hospital-addresses-and-routing.md) | Hospital addresses: one path segment, subdomains mapped later | Accepted | 1 |
| [0021](0021-hospital-isolation-two-locks.md) | Hospital isolation with two locks: EF Core filter and row-level security | Accepted | 1 |
| [0022](0022-server-side-sessions.md) | Server-side sessions behind an HttpOnly cookie, one cookie per area | Accepted | 1 |
| [0023](0023-phone-login-and-password-policy.md) | Phone number login with Identity and a length-based password policy | Accepted | 1 |
| [0024](0024-audit-log.md) | An append-only audit log, written automatically on save | Accepted | 2 |
| [0025](0025-patients-separate-from-logins.md) | Patient records are separate from logins | Accepted | 2 |
| [0026](0026-temporary-passwords-for-staff.md) | Staff accounts start with a one-time temporary password | Accepted | 2 |
| [0027](0027-reset-codes-before-messaging.md) | Patient password reset codes before email and text exist | Superseded by 0043 | 2 |
| [0028](0028-weekly-hours-as-local-times.md) | Weekly hours are local wall-clock times, stored as JSON on their owner | Accepted | 3 |
| [0029](0029-managers-run-assigned-departments.md) | Managers run only the departments assigned to them | Accepted | 3 |
| [0030](0030-time-off-as-instants.md) | Time off is stored as real instants, with the local days kept for display | Accepted | 3 |
| [0031](0031-exclusion-constraints-against-double-booking.md) | The database refuses double booking with exclusion constraints | Accepted | 4 |
| [0032](0032-free-slots-as-a-pure-function.md) | Free slots come from a pure function, and only approved time off blocks them | Accepted | 4 |
| [0033](0033-desk-and-online-booking-rules.md) | The front desk books with wider rules than patients online | Accepted | 4 |
| [0034](0034-tokens-per-doctor-per-day.md) | Tokens are numbered per doctor per day at check-in, and never reused | Accepted | 5 |
| [0035](0035-public-queue-board-tokens-only.md) | The waiting-room screen is public and shows token numbers only | Accepted | 5 |
| [0036](0036-fees-recorded-not-processed.md) | The desk records fees; HMS does not process payments | Accepted | 5 |
| [0037](0037-signed-visits-change-only-by-addendum.md) | Signed visits change only by addendum | Accepted | 6 |
| [0038](0038-patient-summary-without-clinical-notes.md) | Patients read a visit summary; clinical notes stay with doctors | Accepted | 6 |
| [0039](0039-medicine-allergy-check-by-class.md) | Medicines are checked against recorded allergies by drug class, with a reason to override | Accepted | 6 |
| [0040](0040-visit-parts-as-json.md) | A visit's vitals, diagnoses, prescription and addenda are JSON columns | Accepted | 6 |
| [0041](0041-transactional-outbox-for-messages.md) | Messages go through a transactional outbox with a SKIP LOCKED dispatcher | Accepted | 7 |
| [0042](0042-message-channels-and-content.md) | Email and text behind channel adapters, with no clinical content in messages | Accepted | 7 |
| [0043](0043-sensitive-messages-are-wiped.md) | One-time codes are wiped from the outbox once sent | Accepted | 7 |
| [0044](0044-reports-from-appointments-on-read.md) | Reports are computed on request, from appointments only | Accepted | 8 |
| [0045](0045-platform-usage-by-aggregate-system-queries.md) | The platform owner sees usage through aggregate queries in system scope | Accepted | 8 |
| [0046](0046-csv-exports-audited-and-formula-safe.md) | CSV exports are audited and safe to open in a spreadsheet | Accepted | 8 |
| [0047](0047-two-step-login-with-an-authenticator-app.md) | Two-step login uses an authenticator app, with recovery codes | Accepted | 9 |
| [0048](0048-signed-login-challenge.md) | The second login step uses a signed, short-lived challenge | Accepted | 9 |
| [0049](0049-rate-limits-per-client-address.md) | Rate limits per client address, named only by trusted proxies | Accepted | 9 |
| [0050](0050-security-headers-and-content-security-policy.md) | Strict security headers, with a content security policy on every page | Accepted | 9 |
| [0051](0051-backups-with-pg-dump-and-restore-drills.md) | Backups are pg_dump files, proven by monthly restore drills | Accepted | 9 |
