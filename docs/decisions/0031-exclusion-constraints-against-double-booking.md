# ADR-0031: The database refuses double booking with exclusion constraints

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 4

## Context

Two patients, or a patient and the desk, can press "Book" for the same slot at
the same moment. Checking "is it free?" in the application and then inserting
leaves a gap in which both checks pass. Locking the doctor's row for every
booking would work but serialises all booking for that doctor and is easy to
forget in a new code path. The same race applies to one patient being booked
with two doctors at overlapping times.

## Decision

`appointments` has two PostgreSQL exclusion constraints (with `btree_gist`): no
two active, non-walk-in appointments may share a doctor (or a patient) with
overlapping half-open time ranges. Cancelled and No-show appointments are
excluded by the constraint's `WHERE`, so their time is free again at once. The
application still checks first, to give a precise message, and turns the
database's refusal (`23P01`) into `409 slot_taken` or `409 patient_busy`.
Deadlocks and serialization failures under contention become
`409 concurrent_update`.

## Consequences

- Correct under any number of API instances, with no locks in application code.
- Any future code that writes appointments, including imports and Stage 5
  walk-ins, is protected without remembering a rule.
- Walk-ins are left out of the constraint on purpose: they queue rather than
  take a slot (Stage 5).
- Needs the `btree_gist` extension, available on every mainstream PostgreSQL
  host. The migration creates it if missing.
