# ADR-0034: Tokens are numbered per doctor per day at check-in, and never reused

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 5

## Context

The plan says patients are seen in arrival order with a token number. A token
could be given at booking, at check-in, per department or per hospital. Desks
are busy, so two people may check patients in at the same moment, and staff
sometimes check in the wrong patient.

## Decision

The token is given **at check-in**, numbered **per doctor per day** from 1, using
the hospital's atomic counter (`token:{doctor}:{yyyyMMdd}`), with a unique index
on `(doctor_id, local_date, token_number)`. The queue is the doctor's checked-in
patients in token order. An undone check-in loses its token; checking in again
gives a new number. Walk-ins get tokens from the same sequence.

## Consequences

- Arrival order is exact, and booking time never jumps the queue.
- Patients understand "you are token 7 for Dr Raza", and the waiting-room screen
  can show one sequence per doctor.
- Gaps can appear after an undo, which is acceptable: a number that was called
  out never belongs to two people.
- A doctor can still call one patient out of turn; the rest keep their order.
