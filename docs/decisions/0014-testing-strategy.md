# ADR-0014: Testing strategy: real database in tests, Vitest, Playwright later

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

The most serious failures in this system would be data leaking between
hospitals, a role seeing records it should not, double bookings, or wrong
status changes. Those depend on real database behaviour (constraints,
row-level security, transactions) and real HTTP pipeline behaviour
(authorization, middleware). The plan requires tests that run on every commit.

## Options considered

**Backend data in tests:** EF Core in-memory provider or SQLite (fast, but
behave differently from PostgreSQL: no exclusion constraints, no row-level
security, different SQL), or **a real PostgreSQL in Docker via Testcontainers**.

**Backend framework:** xUnit v2, NUnit, MSTest, **xUnit v3** on
Microsoft.Testing.Platform.

**Frontend:** Jest, **Vitest** with Testing Library.

**Browser journeys:** Cypress, **Playwright** (from Stage 2).

## Decision

- Backend unit tests: xUnit v3, plain objects, fixed clocks.
- Backend integration tests: the real API in memory (`WebApplicationFactory`)
  against a real PostgreSQL 17 started by Testcontainers, one container per
  test run.
- Tests run on Microsoft.Testing.Platform (set in `global.json`).
- Frontend: Vitest + Testing Library in jsdom.
- Browser journeys with Playwright from Stage 2, one per role at least.
- A Docker Compose smoke test in CI.

## Why

- Tests that matter most (isolation, permissions, double booking) only mean
  something against the real database engine.
- One shared container keeps the suite fast (Stage 0's integration tests run in
  about 9 seconds).
- xUnit v3 is the current xUnit; the .NET 10 SDK's `dotnet test` requires
  Microsoft.Testing.Platform for it.
- Vitest is fast, works with the same TypeScript and path aliases as the app,
  and needs little configuration.
- Playwright runs real browsers (including mobile sizes) and is reliable in CI.

## Consequences

- Docker is required to run the integration tests locally and in CI (GitHub's
  Ubuntu runners have it).
- Tests must not depend on each other's data; later stages will give each test
  its own hospital (tenant) or reset data between tests.
- Coverage reporting can be added with the Microsoft.Testing.Platform coverage
  extension when we want a coverage gate.
