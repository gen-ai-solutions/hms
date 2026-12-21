# ADR-0018: Use cases query through EF Core directly

- **Status:** Accepted (replaces the data-access part of ADR-0004)
- **Date:** 2026-12-21
- **Stage:** 1

## Context

ADR-0004 said use cases would reach the database "through a narrow interface
owned by Application, not through EF Core types directly". Building Stage 1
showed what that would cost: every list screen needs filtering, sorting,
paging and projections, and hospital isolation relies on EF Core's global query
filters running on every query. A repository per entity would either re-expose
`IQueryable` (so EF Core leaks anyway) or grow a method for every screen.

## Options considered

1. **Repository interfaces per entity:** strict layering; many thin methods,
   duplicated paging and filtering, and easy to bypass the query filter by
   accident with a raw method.
2. **Application references provider-neutral EF Core** and depends on
   `IHmsDbContext` (only the sets use cases need), implemented in Infrastructure.

## Decision

Option 2. `Hms.Application` references `Microsoft.EntityFrameworkCore` (the
provider-neutral core, not Npgsql) and `Microsoft.Extensions.Identity.Stores`.
Use cases depend on `IHmsDbContext`. Anything PostgreSQL-specific (row-level
security, the connection interceptor, migrations, exclusion constraints) stays
in Infrastructure.

## Why

- LINQ queries are checked by the compiler and translated to efficient SQL with
  projections; no hand-written repository per screen.
- Every query goes through the same `DbContext`, so the hospital filter cannot be
  skipped by choosing a different repository method.
- The Domain still references nothing, and Application still knows nothing of
  HTTP or PostgreSQL.

## Consequences

- Application code can use EF Core features; review keeps provider-specific calls
  (for example `EF.Functions.ILike`) out of it.
- The culture analyzers (CA1304, CA1311, CA1862) are switched off in Application
  and Infrastructure, because string calls inside queries run in SQL.
