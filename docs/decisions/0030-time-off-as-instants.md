# ADR-0030: Time off is stored as real instants, with the local days kept for display

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 3

## Context

Unlike weekly hours, time off is about particular dates ("from the 10th to the
12th", "this afternoon from 14:00"), and it must be compared with appointments,
which are instants.

## Decision

`time_off` stores `starts_at` and `ends_at` as UTC instants (end exclusive),
computed with the hospital's time zone: whole days run from local midnight of the
first day to local midnight after the last. It also keeps `start_date`,
`end_date` and `all_day` so screens show what the person entered. Overlap checks
and slot removal compare instants only.

## Consequences

- Changing a hospital's time zone later does not move time off already entered,
  which is the right behaviour for real absences.
- A local time skipped by a daylight-saving change is refused with a clear
  message.
