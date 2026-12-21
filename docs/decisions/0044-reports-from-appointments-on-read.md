# ADR-0044: Reports are computed on request, from appointments only

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 8

## Context

Management and managers need figures: appointments, no-shows, waiting times,
doctor workload and fees. Management must never see clinical notes (a rule
from the plan), and reports are often downloaded and shared further than any
screen.

Two common designs are a reporting table filled by a nightly job, or a
read replica with a reporting tool on top.

## Decision

Reports are computed when they are asked for, from the `appointments` table
only. The service reads a narrow projection (ids, dates, status, source, times,
fee) and adds up in memory. Nothing in a report is read from `visits`.

## Consequences

- No clinical information can reach a report, because the report never reads
  where it lives. Diagnosis counts (for example "most common diagnoses") are
  left out on purpose; if a hospital needs them later they belong in a separate
  report for doctors, with its own access rule.
- Figures are always current: there is no job to fail and no "data as of last
  night".
- A period is capped at 366 days, which bounds the work one request can ask for.
- If a hospital outgrows in-memory totals, the same records can be built by SQL
  `GROUP BY` queries without changing the API.
