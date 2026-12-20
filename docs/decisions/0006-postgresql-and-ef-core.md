# ADR-0006: PostgreSQL 17 with EF Core, snake_case, no generic repository

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

The system stores structured clinical data for many hospitals. It needs
reliable transactions, a guarantee that two patients cannot book the same
doctor at the same time, strong separation between hospitals, flexible fields
for clinical data, and a versioned history of schema changes. The plan chose
PostgreSQL and Entity Framework Core.

## Options considered

**Database:** SQL Server (good .NET fit, licence cost), MySQL (fewer features we
need), MongoDB (weak for relational clinical data and reporting), **PostgreSQL**.

**Data access:** Dapper (fast, hand-written SQL, no migrations), raw ADO.NET,
**EF Core** with the Npgsql provider.

**PostgreSQL version:** 18 (newest; its Docker image changes the data directory
layout) or **17** (mature, supported until 2029).

**On top of EF Core:** a generic repository layer, or **use `DbContext` directly
behind a narrow application interface**.

## Decision

- PostgreSQL 17.
- EF Core 10 with Npgsql, migrations for every schema change.
- snake_case naming through `EFCore.NamingConventions`.
- No generic repository; `HmsDbContext` is the unit of work.

## Why

- **PostgreSQL** gives exclusion constraints (the database itself refuses
  double bookings, Stage 4), row-level security (a second lock between
  hospitals, Stage 1), JSON columns for flexible clinical fields, and it is free
  and available on every hosting platform.
- **17 over 18:** every library and hosting provider supports it well today; we
  can move to 18 later with a routine upgrade.
- **EF Core** gives global query filters (automatic hospital filter on every
  query), migrations that are reviewed like code, and LINQ queries checked by
  the compiler. Hot paths can still use raw SQL through EF Core.
- **snake_case** makes the database read naturally to anyone using SQL directly
  (reports, support) and matches the table names in the plan.
- **No generic repository:** `DbContext` already is a unit of work and each
  `DbSet` a repository. Wrapping them hides features we need (query filters,
  projections, `AsNoTracking`, split queries) and adds code with no benefit.

## Consequences

- Developers need Docker to run PostgreSQL locally; integration tests use a
  real PostgreSQL (see ADR-0014), never an in-memory substitute.
- A test fails if the model changes without a migration.
- The EF Core and Npgsql versions are kept in step (both 10.x).
