# ADR-0036: The desk records fees; HMS does not process payments

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 5

## Context

Outpatient fees are usually paid at the counter in cash, by card on the
hospital's own machine, by bank transfer or by mobile wallet. Taking payments
online would need a payment provider account, contracts and card-data rules
that are out of scope for this work.

## Decision

HMS records, once per appointment, that the fee was paid (method, a per-hospital
receipt number `RCT-000001`, who and when) or waived (with a required reason).
It never takes card numbers or moves money. Receipt numbers come from the
hospital's atomic counter and are taken only after the checks pass, so refused
payments leave no gaps.

## Consequences

- Works with whatever the hospital already uses at the counter.
- Daily takings by method can be reported from the appointments table (Stage 8).
- Online payment can be added later as another way to settle the same fee,
  without changing how the desk works.
- Refunds are not recorded yet; a fee taken by mistake is corrected outside HMS
  for now and noted in the cancellation reason.
