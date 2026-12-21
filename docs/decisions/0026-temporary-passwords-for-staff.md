# ADR-0026: Staff accounts start with a one-time temporary password

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 2

## Context

Management creates staff accounts. Staff may not have email, and messaging
arrives only in Stage 7. Management must never know a colleague's real password.

## Options considered

1. **Management types the password:** management knows it forever.
2. **An invitation link by email or text:** needs Stage 7 and an email address.
3. **A generated temporary password shown once, which must be changed at first
   login.**

## Decision

Option 3. Passwords look like `tiger-4821-river` (two words and four digits,
about 40 bits), easy to read out in person. They are returned once and stored
only as a hash. `mustChangePassword` blocks every endpoint except "who am I",
log out and change password until the person chooses their own. Management
resets a forgotten staff password the same way, which also ends the person's
sessions and clears any lockout.

## Consequences

- No messaging dependency for staff onboarding.
- Management must hand the password over safely (in person or by phone).
- An invitation link can be added in Stage 7 without changing this flow.
