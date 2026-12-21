# ADR-0047: Two-step login uses an authenticator app, with recovery codes

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 9

## Context

A password alone protects records of many patients. The plan asks for two-step
login for staff. Options were a code by text message, a code by email, or an
authenticator app (TOTP).

## Decision

- Two-step login uses an authenticator app (RFC 6238 TOTP, 6 digits, 30 seconds),
  through ASP.NET Core Identity's authenticator token provider.
- Any account may turn it on; it is optional in this stage, and the go-live
  checklist asks every management account and the platform owner to use it.
- Turning it on needs a working code; it gives 10 single-use recovery codes, shown
  once; it logs out the account's other devices.
- Turning it off needs the password, and replaces the key.
- Management can turn it off for a colleague who lost their phone (never for
  themselves through that route); the colleague is logged out everywhere.
- The last accepted code is stored and refused if used again.

## Consequences

- No SMS provider is needed (none is chosen yet), there is no per-message cost, and
  codes cannot be stolen by SIM swap.
- People need a smartphone app; recovery codes cover a lost phone, and management
  covers lost recovery codes. The platform owner has no one above them, so the
  checklist asks them to store recovery codes offline.
- A hospital-wide "required for all staff" switch can be added later on top of this.
