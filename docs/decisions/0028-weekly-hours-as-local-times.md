# ADR-0028: Weekly hours are local wall-clock times, stored as JSON on their owner

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 3

## Context

A doctor's clinic is "Monday 09:00 to 13:00" in the hospital's time, whatever the
date. Many Pakistani doctors run a morning and an evening clinic. Hours are
always read together with the doctor, department or hospital they belong to.

## Options considered

1. **UTC times in a `schedules` table, one row per session:** a time zone or
   daylight-saving change would shift every clinic.
2. **Local times in a `schedules` table:** correct, but an extra table and join
   for data never queried on its own.
3. **Local times as a JSON list on the owner.**

## Decision

Option 3: `opening_hours` on `hospital_settings` and `departments`, `schedule` on
`doctors`, each a `jsonb` list of `{ day, start, end }`. The domain validates the
list (order, overlaps, at most four periods a day). Slots are worked out by
turning a local date and time into an instant with the hospital's time zone
(`HospitalClock.ToUtc`) only when needed.

## Consequences

- A schedule change takes effect for slots not yet booked; booked appointments
  keep their time (Stage 4 shows clashes to the desk).
- Searching "who works on Mondays" needs JSON queries; if reports need it, a
  generated column or view can be added later.
