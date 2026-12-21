# ADR-0004: Layered architecture in a modular monolith

- **Status:** Accepted; the data-access consequence is replaced by [ADR-0018](0018-application-uses-ef-core.md)
- **Date:** 2026-12-20
- **Stage:** 0

## Context

The backend will hold rules that matter a great deal: hospital isolation, who
may see a patient record, which appointment status changes are allowed, how
free slots are made, and double-booking protection. These rules must be easy to
test and must not depend on the web framework or the database library. The
team is small and the system must be simple to deploy and run.

## Options considered

1. **Microservices** (booking, records, messaging as separate services):
   independent scaling, but distributed transactions, network failures, and
   much more to deploy and monitor. Too heavy for the team and the stage.
2. **A single project with folders:** simplest, but nothing stops a screen
   endpoint from reaching straight into the database or rules from depending on
   HTTP types; boundaries erode.
3. **One deployable app split into layered projects** (Domain, Application,
   Infrastructure, Api), with compile-time dependency direction.

## Decision

A modular monolith with four projects. References point inward only:
`Api → Application/Infrastructure`, `Infrastructure → Application`,
`Application → Domain`. Domain references nothing. Application does not
reference ASP.NET Core or EF Core.

## Why

- The compiler enforces the boundaries; a wrong reference fails the build.
- Business rules can be unit-tested with plain objects (as `EntityTests` and
  `SystemInfoServiceTests` already show).
- Swapping or upgrading the database library, web framework or hosting touches
  only the edge.
- One process is one thing to deploy, log and monitor. If one area ever needs to
  scale or be released on its own, its layers are already separate enough to
  pull out.

## Consequences

- Slightly more ceremony than one project: an interface in Application, an
  implementation in Infrastructure, registration in each layer's
  `Add...()` method.
- Use cases reach the database through a narrow interface owned by Application
  (introduced in Stage 1), not through EF Core types directly.
