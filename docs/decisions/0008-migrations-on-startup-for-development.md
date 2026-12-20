# ADR-0008: Apply migrations on startup only in development

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

Database migrations must be applied before the API serves requests. In
development the stack should start with one command; in production, several
API instances may start at once, and a failed migration must not leave the
system half-upgraded.

## Options considered

1. **Always migrate on startup:** simplest, but several instances can race to
   migrate, and the app's database user needs permission to change the schema.
2. **Never migrate on startup; always a manual or pipeline step:** safest for
   production, but makes local setup and tests clumsy.
3. **A setting:** on for local, Compose and tests; off for hosted environments,
   which run migrations as a separate deployment step.

## Decision

Option 3. `Database:ApplyMigrationsOnStartup` (default `false`, `true` in
`appsettings.Development.json` and Docker Compose, set by the test host).
Migrations run in `DatabaseMigrationHostedService.StartingAsync`, which the host
calls before any other hosted service, including the web server.

## Why

- One-command start locally, and tests always run against the current schema.
- Production stays safe: from Stage 9 the deployment pipeline applies an
  idempotent migration script or migration bundle once, before new instances
  start, using a database user with schema rights the app itself does not need.
- Running inside a hosted lifecycle service (instead of code after
  `app.Build()`) means requests never reach an unmigrated database, a failure
  stops startup, and the in-memory test host behaves exactly like production.

## Consequences

- The production deployment (Stage 9) must include the migration step.
- Migrations should be backward compatible with the previous app version where
  practical, so a rollout can proceed instance by instance.
