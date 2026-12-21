# ADR-0043: One-time codes are wiped from the outbox once sent

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 7
- **Supersedes:** [ADR-0027](0027-reset-codes-before-messaging.md) for how codes are delivered

## Context

Password reset codes are hashed in their own table (Stage 2), but to send one by
text, the outbox must hold it in plain text until it goes. Management can read
the outbox.

## Decision

Messages holding a code are marked sensitive. The outbox screen never shows
their body; the body is replaced with "(removed: it held a one-time code)" as
soon as the message is sent, given up or cancelled; and such a message cannot be
sent again. Outside Development, the log sender never writes message bodies.

## Consequences

- A code exists in plain text only for the seconds between the request and the
  send, and only in the database.
- A code that failed to send cannot be resent; the person asks for a new one,
  which also invalidates the old one.
