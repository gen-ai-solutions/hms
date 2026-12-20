# ADR-0007: Version 7 GUIDs for ids

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

Every stored record needs an id. The choice affects database performance,
security (can ids be guessed?), and whether code can create an id before saving.

## Options considered

1. **Auto-increment integers:** compact and fast, but guessable (patient 1001,
   1002, ...), reveal volume to competitors and outsiders, and need a database
   round trip before the id is known.
2. **Random GUIDs (version 4):** unguessable and created anywhere, but random
   order scatters inserts across the primary key index, which slows large
   tables.
3. **Version 7 GUIDs:** 128-bit, created anywhere, start with a millisecond
   timestamp so they sort in creation order, with random bits after.

## Decision

Version 7 GUIDs, created in the application by `Entity` (`Guid.CreateVersion7()`,
built into .NET 9 and later), stored in PostgreSQL `uuid` columns.

## Why

- New rows land at the end of the index, like integers, so inserts stay fast.
- Ids cannot be enumerated, which matters for patient records even though every
  request is also permission-checked.
- An id exists before the row is saved, which keeps code simple when several
  related records are created together.

## Consequences

- Ids reveal roughly when a record was created (to the millisecond). That is
  acceptable; creation times are not secret.
- Ids are 16 bytes instead of 4 or 8. Acceptable at our scale.
- Human-friendly numbers (patient record number, token number at check-in) are
  separate fields, not the id.
