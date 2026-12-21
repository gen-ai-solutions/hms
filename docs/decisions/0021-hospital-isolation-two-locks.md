# ADR-0021: Hospital isolation with two locks: EF Core filter and row-level security

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 1

## Context

Many hospitals share one database. A single missing `WHERE hospital_id = ...`
would show one hospital's patients to another: the worst failure the system
could have. The plan promised a server-side filter on every query and
PostgreSQL row-level security as a second lock.

## Options considered

1. **One database per hospital:** strongest separation, but migrations, backups,
   connections and reports multiply with every customer.
2. **One schema per hospital:** similar operational cost, awkward with EF Core.
3. **Shared tables with a `hospital_id` column**, protected by an application
   filter and by database policies.

## Decision

Option 3, with two independent locks.

**First lock (application):** `ITenantContext` holds the scope chosen for the
request (`Hospital`, `Platform`, `System` or `None`). Every entity marked
`IHospitalOwned` gets an EF Core global query filter
`HospitalId == current hospital`, which matches nothing when no hospital is in
scope. `SaveChanges` stamps the hospital id on new rows and refuses to write a
row for another hospital or move a row between hospitals.

**Second lock (database):** every hospital-owned table has `ENABLE` and `FORCE ROW
LEVEL SECURITY` with a policy comparing `hospital_id` to the connection setting
`app.hospital_id`. An EF Core connection interceptor sets `app.scope` and
`app.hospital_id` on every connection open, with parameters. The API connects
as `hms_app`, a role without superuser or `BYPASSRLS` (superusers ignore
policies); migrations run as the schema owner through a separate connection string.

**Scope rules:** the tenant middleware picks the hospital from the URL and
refuses a session belonging to another hospital. `System` scope (all hospitals)
is only entered by trusted code: startup seeding, scheduled jobs and
platform-wide counts. It can never come from a request.

## Why

- Either lock alone stops a leak; a bug must defeat both.
- The database lock also covers hand-written SQL, reporting queries and any
  future tool that connects to the database.
- Shared tables keep operations simple: one migration run, one backup.

## Consequences

- Every migration that creates a hospital-owned table must call
  `EnableHospitalIsolation`. A test fails if any table with a `hospital_id`
  column lacks forced row-level security.
- Local and hosted databases need the `hms_app` role (created by
  `ops/postgres/init/10-app-role.sh` in Docker).
- Integration tests run as `hms_app` too, so they exercise the policies.
