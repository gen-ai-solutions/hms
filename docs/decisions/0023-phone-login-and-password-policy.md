# ADR-0023: Phone number login with ASP.NET Core Identity and a length-based password policy

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 1

## Context

The plan chose phone number and password for every login. People write
Pakistani numbers many ways (`0300 1234567`, `+92 300 1234567`, `923001234567`).
One phone number may belong to accounts at several hospitals (each patient
registers separately at each hospital, the plan's default), but never to two
accounts at the same hospital.

## Decision

- `PhoneNumber` normalises input to E.164 (`+923001234567`). Login numbers in
  Pakistan must be mobiles.
- ASP.NET Core Identity stores users. Its user name must be globally unique, so it
  is `{hospital id}:{phone}` (`platform:{phone}` for the platform owner).
- Password policy: at least 8 characters, at least 3 different characters, not a
  common password, and not containing the user's phone number. No forced capitals
  or symbols.
- Lockout: 5 wrong passwords lock the account for 15 minutes.
- Login answers "wrong phone number or password" for both unknown numbers and
  wrong passwords, and hashes a dummy password for unknown numbers so timing
  does not reveal which numbers are registered.

## Why

- Identity provides proven password hashing (PBKDF2), lockout and security stamps.
- Length plus a block list follows current guidance (NIST SP 800-63B); forced
  symbols mostly produce predictable passwords such as `Password1!`.

## Consequences

- Phone numbers are stored only in normalised form, so search and uniqueness work.
- Two-step login for staff is added in Stage 9.
