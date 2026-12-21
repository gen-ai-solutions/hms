# ADR-0039: Medicines are checked against recorded allergies by drug class, with a reason to override

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 6

## Context

Prescribing a medicine a patient is allergic to is a common, serious error.
Allergies are recorded as coded drug classes (ADR from Stage 2). A full drug
database with interactions is a licensed product and out of scope.

## Decision

`MedicineAllergyCheck` holds, for each medicine allergen class, common generic
and Pakistani brand names (for example amoxicillin, co-amoxiclav and Augmentin
for penicillins). Saving a visit whose prescription matches a recorded medicine
allergy is refused with `allergy_warning` on that line, unless the doctor gives
a reason, which is stored on the line and shown with it.

## Consequences

- The common mistakes are caught, and an override is a deliberate, recorded act.
- Names not on the list are not caught; the screen and the manual say this is a
  safety net and the doctor stays responsible.
- A licensed drug database can replace the name list later behind the same check.
