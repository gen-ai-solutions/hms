# ADR-0038: Patients read a visit summary; clinical notes stay with doctors

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 6

## Context

Patients should have their diagnosis, prescription and advice in writing. The
doctor's working notes (history, examination, differential, reasoning) are
written for other clinicians, may contain shorthand and thoughts not meant as
conclusions, and the plan treats them as clinical notes that non-clinical staff
never see.

## Decision

The visit has a separate `clinicalNotes` field for doctors. The patient's view
(`PatientVisitDto`) has no such field at all: it shows vitals, complaint,
diagnoses, prescription, advice, follow-up and addenda of signed visits. The
desk sees only that a follow-up is due. Management and managers have no route to
visit content. Doctors see a patient's signed history only when the patient is,
or was, booked with them.

## Consequences

- Doctors write the advice field for the patient and the notes field for
  colleagues.
- A patient who wants the full notes asks the hospital, as with paper records;
  HMS does not decide that for the hospital.
- The rule is enforced by the shape of each answer, so a new screen cannot leak
  notes by accident.
