# ADR-0022: Server-side sessions behind an HttpOnly cookie, one cookie per area

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 1

## Context

The plan requires staff sessions to end after 30 minutes idle and accounts to be
lockable. The web app calls the API from its server (ADR-0012), so a sliding
cookie refreshed by the API would only reach the browser on form posts, not on
page loads; sessions would expire while people were actively reading pages. We
also need "log out everywhere" when a password changes or an account is disabled.

## Options considered

1. **JWT access and refresh tokens:** stateless, but revocation needs a deny-list
   anyway, and tokens in JavaScript-readable storage are exposed to XSS.
2. **ASP.NET cookie with sliding expiry only:** cannot enforce idle time
   reliably through the web app's server, and cannot revoke.
3. **An encrypted HttpOnly cookie carrying a session id, checked against a
   `user_sessions` row on every request.**

## Decision

Option 3. Login creates a `user_sessions` row with an idle limit (30 minutes for
staff and the platform owner, 8 hours for patients) and an absolute limit
(12 hours for staff, 7 days for patients). Each request validates the session
and refreshes its last-seen time at most once a minute. Logout, a password
change or disabling an account revokes sessions.

The web app stores the API's cookie under a name and path per area:
`hms_s_platform` on `/platform` and `hms_s_<hospital>` on `/<hospital>`. It is
`HttpOnly`, `Secure` in production and `SameSite=Lax` (so links in reminder
emails open signed in); server actions check the request origin against
cross-site posts.

## Why

- Idle and absolute limits hold regardless of how pages are loaded.
- Revocation is immediate.
- No token is ever readable by JavaScript.
- A person can be signed in at two hospitals in one browser, and a hospital's
  cookie is never sent to another hospital's pages.

## Consequences

- One small indexed lookup per authenticated request.
- Old session rows should be cleaned up periodically (scheduled job, Stage 7).
