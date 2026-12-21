# ADR-0041: Messages go through a transactional outbox with a SKIP LOCKED dispatcher

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 7
- **Supersedes:** the plan's "background jobs with Hangfire" for messages

## Context

Confirmations must go out only for bookings that really happened, and must not
be lost if the mail server is down. Reminders must go out at a set time before
each appointment, and stop if it is moved or cancelled. The API may run as
several instances. The plan pencilled in Hangfire for scheduled work.

## Decision

Messages are rows in a `notifications` table, added in the same transaction as
the change they describe, with a `send_after` time. A hosted dispatcher on each
instance selects due rows with `FOR UPDATE SKIP LOCKED`, checks each is still
wanted, sends it through a channel adapter, and records the result, with retries
after 1, 2, 4 and 8 minutes and a final "failed" after five tries.

## Consequences

- No message without its change, no change without its messages.
- Several instances share the work without sending twice, and without a lock
  service or leader.
- Reminders are ordinary rows, so moving an appointment cancels and re-queues
  them in one place, and management can see exactly what was sent.
- No new dependency. If later stages need general scheduled jobs (reports,
  clean-up), Hangfire can still be added; messages do not need it.
- Sending holds the rows' locks during the SMTP call; batches are small (50)
  to keep that short.
