# ADR-0032: Free slots come from a pure function, and only approved time off blocks them

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 4

## Context

Free slots depend on weekly sessions, slot length, holidays, time off, existing
appointments, the time zone (including daylight-saving changes in zones that
have them) and how soon a booking may start. Mixing this with database queries
makes the edge cases hard to test. Separately, a doctor's time-off request may
be declined, so it is unclear whether a waiting request should hide slots.

## Decision

`SlotCalculator.FreeSlots` is a pure function in the domain. It receives the
schedule, slot length, date range, zone, holidays, busy spans and the earliest
allowed start, and returns slots. `BookingEngine` gathers the inputs and calls
it; the same function is used to show slots and to check a chosen time, so the
two never disagree. Slots are generated, not stored.

Only **approved** time off counts as busy. A waiting request leaves slots open.
When time off is approved after bookings exist, those bookings are listed for
the desk under "Needs attention" rather than cancelled automatically.

## Consequences

- Every rule (partial last slot, split sessions, holidays, DST gaps, midnight)
  is covered by fast unit tests.
- Changing a schedule takes effect at once for new bookings, without a rebuild
  job, and never moves appointments already booked.
- A declined request never costs a patient a slot; the price is a short list of
  appointments for the desk to move when time off is approved late.
