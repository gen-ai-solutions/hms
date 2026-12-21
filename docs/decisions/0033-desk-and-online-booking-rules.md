# ADR-0033: The front desk books with wider rules than patients online

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 4

## Context

Patients book themselves online, and many others book by phone or at the
counter, often without an account. The hospital wants guard rails online
(notice before a visit, a cut-off for changes, no hoarding of slots) but the desk
must be able to fit in a patient who is standing in front of it.

## Decision

| Rule | Online | Desk |
| --- | --- | --- |
| Minimum notice | Hospital setting (default 60 minutes) | None |
| How far ahead | Hospital setting (default 30 days) | 90 days |
| Change or cancel | Before the cut-off (default 2 hours) | Any time while booked; cancel needs a reason |
| Upcoming per patient | At most 5 | No limit |
| One per doctor per day | Yes | Yes |
| Plan's monthly limit | Yes | Yes |

The desk (managers and management) works across all departments, unlike
schedules, which managers change only for their own departments: one counter
usually serves the whole hospital. Patients the desk registers have a record and
an MRN but no account. Online sign-up never attaches itself to such a record,
because anyone who knew a patient's phone number and date of birth could then
claim it; instead the desk gives the patient online access in person (a login on
the same record, with a temporary password).

## Consequences

- Online limits protect the schedule without blocking real-world desk work.
- Every desk action is in the audit log with who did it, so the wider rules
  stay accountable.
- If a hospital later wants per-department desks, the desk policy can add the
  existing department check without changing the booking rules.
