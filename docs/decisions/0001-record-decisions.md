# ADR-0001: Record design decisions as ADRs in the repository

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

HMS will be built over ten stages and maintained for years. People reviewing a
stage, or joining later, need to know not only how the system works but why it
was built that way, so they don't undo a good decision or keep a bad one by
accident. The project owner asked for a document explaining why each pattern
and choice was made.

## Options considered

1. **A "why" section inside the technical document:** one place, but long
   reasoning buries the how-to, and changes to a decision overwrite its history.
2. **A wiki or external document:** easy to edit, but drifts away from the code
   and is not reviewed with the change that needs it.
3. **Architecture decision records (ADRs) in the repository:** one short file
   per decision, reviewed in the same pull request as the code.

## Decision

Use ADRs in `docs/decisions/`, one per significant decision, using the
[template](0000-template.md) (context, options, decision, why, consequences).

## Why

- Each decision is small enough to read in two minutes.
- The options that were *rejected* are recorded, which is what a later reader
  most often needs.
- Accepted records are never rewritten; a changed decision gets a new record
  that supersedes the old one, so the history stays honest.
- Living next to the code, they are reviewed with the change that makes them.

## Consequences

- Every stage must add records for its decisions; the PR template checks this.
- The technical documentation links to records instead of repeating reasoning.
