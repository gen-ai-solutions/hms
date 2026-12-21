# ADR-0025: Patient records are separate from logins

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 2

## Context

In Pakistan one phone often serves a whole family: a parent books for children,
a son books for his mother. The front desk also registers walk-in patients who
have no account and may never want one.

## Options considered

1. **Patient fields on the user account:** one person per login; families need
   several phones; walk-ins need fake accounts.
2. **A patient record that may belong to an account.**

## Decision

Option 2. `Patient` has an optional `UserId` and an `IsAccountHolder` flag. One
account may look after up to 10 records (a unique index allows only one account
holder per account). Medical record numbers are per hospital, issued by a
row-locked counter so they never repeat and have no gaps. A record already linked
to one account cannot be moved to another.

## Consequences

- Booking (Stage 4) asks "for whom?" when an account has several records.
- The desk can register and later link walk-ins.
- Phone numbers on patient records are not unique; only logins are.
