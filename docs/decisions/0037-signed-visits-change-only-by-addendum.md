# ADR-0037: Signed visits change only by addendum

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 6

## Context

A visit record is what the doctor found and decided, and what the patient was
told. It may be read later by another doctor, an insurer or a court. Doctors
also make mistakes and get results after the visit.

## Decision

A visit is a draft until its doctor signs it. A signed visit (`Final`) is never
edited; corrections and later information are added as addenda, each with the
time and the doctor's name. Drafts are visible only to their doctor. Signing
needs at least a complaint or a diagnosis.

## Consequences

- What a patient received is always readable as it was, with any correction
  next to it.
- Doctors need to finish and sign: "Still to sign" lists what is open from the
  last 30 days.
- Addenda cannot be removed. A wrong addendum is corrected by another addendum.
