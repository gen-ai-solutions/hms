# ADR-0048: The second login step uses a signed, short-lived challenge

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 9

## Context

Between the password and the code, the server must remember that the password was
right, without giving a session. ASP.NET Identity's usual way is a second cookie
for the "two-factor user id", which suits Identity's own pages but not our API and
web-app split, where the web app's server calls the API.

## Decision

The password step answers `{ twoStepRequired, challenge, expiresAt }`. The challenge
is the user id, the hospital (or "platform") and the account's security stamp,
protected by ASP.NET Data Protection (encrypted and signed) with a 5-minute expiry.
The code step sends it back. The web app keeps it in the login form, not in the
address bar or a cookie.

## Consequences

- No table, no cookie, nothing to clean up; the challenge cannot be read or forged.
- It works only where it was issued, and stops working when the password or the
  two-step setting changes, because those change the security stamp.
- Data Protection keys are already kept in the database (Stage 1), so every API
  instance can read a challenge another issued.
