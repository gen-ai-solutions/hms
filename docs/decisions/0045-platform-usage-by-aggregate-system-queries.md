# ADR-0045: The platform owner sees usage through aggregate queries in system scope

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 8

## Context

The platform owner needs to see how each hospital uses its plan (appointments
this month, active staff and doctors, patients) to manage plans and spot
hospitals that have stopped using the system. The owner must never read a
hospital's records ([ADR-0021](0021-hospital-isolation-two-locks.md)), and in
platform scope row-level security hides every hospital-owned row.

Options were: keep running counters on the `hospitals` row, give the owner a
hospital scope per hospital, or read counts in the system scope.

## Decision

`PlatformReportService` reads the hospital list in platform scope, then switches
the request to the **system** scope and runs only grouped counts: appointments
per hospital and day, accounts per hospital, patients per hospital. It selects
no name, phone number, note or other field about a person, writes nothing, and
the endpoint is limited to the platform owner.

## Consequences

- The counts are exact and match what the plan limits count, with no counters
  to keep in step.
- The system scope is used by a request for the first time, so the rule is
  narrow and tested: a test checks that no patient name appears in the report.
- Any future field on this report must be an aggregate; reviewers should treat
  a per-person field here as a breach of the isolation rule.
