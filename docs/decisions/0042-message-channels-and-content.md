# ADR-0042: Email and text behind channel adapters, with no clinical content in messages

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 7

## Context

Hospitals in Pakistan reach patients by SMS and WhatsApp more than email, but
each needs an account with a provider, which only the hospital can open. Email
can be sent through any SMTP server. Messages can be read by anyone holding the
patient's phone.

## Decision

Each channel has an `IMessageSender` adapter chosen by configuration: email by
SMTP or to the log; texts to the log until a provider is chosen. Patients get
email when their record has an address, otherwise a text. Message templates say
who, where and when, never why: no reason for the visit, diagnosis or medicine.
Emails name the hospital as the sender.

## Consequences

- A real SMS or WhatsApp provider is one new adapter and a setting.
- Local development catches email in Mailpit, so nothing reaches real inboxes.
- A lost or shared phone shows an appointment time, not health information.
- Until a provider is set up, patients without an email address get no messages
  in production; the outbox shows them as sent to the log. The go-live checklist
  (Stage 9) includes choosing a provider.
