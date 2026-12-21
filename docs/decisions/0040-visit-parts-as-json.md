# ADR-0040: A visit's vitals, diagnoses, prescription and addenda are JSON columns

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 6

## Context

The plan listed `prescription_items` as its own table. A visit's parts are
always read and written together with the visit, and a visit is saved whole by
one doctor at a time.

## Decision

`vitals`, `diagnoses`, `prescription` and `addenda` are `jsonb` columns on
`visits`, mapped with value comparers so EF notices changes. Each part is a
small value type with its own checks in the domain.

## Consequences

- Saving a visit is one row update, and the concurrency token covers the whole
  record.
- Reports that need medicines or diagnosis codes (Stage 8) read them with
  `jsonb_array_elements`, and a GIN index can be added if they become slow.
- Supersedes the `prescription_items` and `follow_ups` rows of the planned
  tables in the database chapter: follow-ups are a date and note on the visit.
