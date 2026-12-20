# ADR-0005: Minimal APIs with feature endpoint modules

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

ASP.NET Core offers two ways to write HTTP endpoints: MVC controllers and
minimal APIs. The API will grow to dozens of endpoints grouped by area
(platform, accounts, setup, booking, clinic day, records, reports), most of them
thin: check permission, call a use case, return the result.

## Options considered

1. **MVC controllers:** familiar, attribute routing, filters. More ceremony per
   endpoint (classes, base types, action results) and slower startup.
2. **Minimal APIs, all in `Program.cs`:** quick to start, unreadable within a
   few stages.
3. **Minimal APIs in feature modules:** one static class per area with a
   `Map<Area>Endpoints` extension, combined with route groups.

## Decision

Minimal APIs in feature modules under `Hms.Api/Endpoints/`, mapped under a
versioned `/api/v1` route group. Handlers return `TypedResults`.

## Why

- Each area's routes are in one file; handlers stay thin and readable.
- Route groups let later stages apply authorization policies, hospital
  resolution and rate limits to a whole area in one line.
- `TypedResults` let the OpenAPI document describe responses without extra
  attributes.
- Minimal APIs are where ASP.NET Core's new features land first, and they are
  faster to start, which helps tests.

## Consequences

- Validation uses the built-in minimal API validation (or endpoint filters)
  rather than MVC model binding conventions.
- The `/api/v1` prefix gives us room for `/api/v2` if a breaking change is ever
  needed.
