# ADR-0027: Patient password reset codes before email and text exist

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 2

## Context

Patients need to reset a forgotten password from Stage 2, but email and text
messages are built in Stage 7, and sending real messages needs an account with a
provider that only the hospital owner can set up.

## Decision

Build the full reset flow now behind `IPasswordResetNotifier`. Codes are six
digits, hashed, valid for 15 minutes, burnt after 5 wrong tries, at most 3 per
account per hour, and the request answers the same whether or not the number has
an account. Until Stage 7, `LoggingPasswordResetNotifier` writes the code to the
server log in Development only; in any other environment it logs only that a
code was issued. Stage 7 replaces the notifier with one that sends email and
text, with no change to the flow or the screens.

## Consequences

- In a non-development deployment before Stage 7, patients cannot receive codes;
  management or the desk resets their password instead (documented in the
  manuals).
- Integration tests capture codes with a test notifier.
