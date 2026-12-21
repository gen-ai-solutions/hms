# 17. Security hardening

Stage 9 adds the protections a system holding patient records needs before real
use: a second step at login, limits on repeated attempts, and strict response
headers. It also checks the existing ones end to end.

## 17.1 Two-step login

Any account (platform owner, management, managers, doctors, patients) can turn on
two-step login. After the right password, HMS asks for the 6-digit code from an
authenticator app (Google Authenticator, Microsoft Authenticator and others,
standard TOTP: RFC 6238, 30-second steps). It is optional per person in this
stage; the go-live checklist recommends it for every management account and the
platform owner ([ADR-0047](../decisions/0047-two-step-login-with-an-authenticator-app.md)).

### Turning it on

| Step | Endpoint | What happens |
| --- | --- | --- |
| 1 | `POST …/auth/two-step/setup` | A new secret key; answers the key (grouped in fours) and an `otpauth://` link. The screen draws the QR code on the Next.js server, so the key never goes to a QR service |
| 2 | `POST …/auth/two-step/enable` `{ code }` | The code from the app proves it is set up. Two-step turns on, other devices are logged out, and 10 recovery codes are answered **once** |
| — | `GET …/auth/two-step` | `{ enabled, recoveryCodesLeft }` |
| — | `POST …/auth/two-step/recovery-codes` `{ password }` | 10 new codes; the old ones stop working |
| — | `POST …/auth/two-step/disable` `{ password }` | Off, and the key is replaced so the old app cannot produce codes |
| — | `POST /h/{slug}/staff/{id}/reset-two-step` (management) | Off for a colleague who lost their phone; they are logged out everywhere |
| — | `POST /h/{slug}/desk/patients/{id}/reset-password` (desk) | A new temporary password given in person also turns a patient's two-step login off |

`…` is `/api/v1/platform` or `/api/v1/h/{slug}`. Every change is in the audit log
(`TwoStepEnabled`, `TwoStepDisabled`, `RecoveryCodesRenewed`).

### Logging in

```
POST …/auth/login { phone, password }
  ├─ no two-step:  200 { me }                          (session cookie set)
  └─ two-step on:  200 { twoStepRequired: true, challenge, expiresAt }   (no cookie)
POST …/auth/login/two-step { challenge, code }
  └─ 200 { me }                                         (session cookie set)
```

The **challenge** proves the password step passed. It is the user id, the
hospital (or "platform") and the account's security stamp, encrypted and signed
by ASP.NET Data Protection with a 5-minute expiry
([ADR-0048](../decisions/0048-signed-login-challenge.md)). So it:

- needs no table and cannot be read or forged;
- works only in the hospital (or platform) that issued it;
- stops working when the password changes or two-step is turned on or off (both
  change the security stamp);
- expires after 5 minutes (`401 two_step_expired`: start again).

The **code** may be the app's 6 digits, typed with or without a space, or one
recovery code (`XXXXX-XXXXX`, any case, with or without the dash, usable once).

| Rule | Why |
| --- | --- |
| Wrong codes count toward the same lockout as wrong passwords (5, then 15 minutes, `403 locked_out`) | Six digits can be guessed in bulk without it |
| The last accepted app code is stored and refused if used again | Identity accepts codes for a short while either side of now; someone who saw a code over a shoulder cannot reuse it |
| A disabled account is refused after a correct code | Same rule as the password step |
| The login answer for a two-step account sets no cookie | A correct password alone gives no access to anything |

In the web app the login form handles both steps: the challenge comes back to the
form as data and is kept in a hidden field (never in the address bar), and is
kept after a wrong code so the person can try again.

## 17.2 Rate limits

Account lockout protects each account. Rate limits protect the platform from one
address trying many accounts, sending a flood of reset texts (each costs money),
or flooding the API ([ADR-0049](../decisions/0049-rate-limits-per-client-address.md)).

| Policy | Applies to | Default |
| --- | --- | --- |
| `auth` | Login, two-step code, sign-up, reset password (platform and hospitals) | 10 a minute per address |
| `reset-codes` | Ask for a reset code | 5 per 15 minutes per address |
| Global | Every request except `/health` | 1,200 a minute per address |

A refused request answers `429` with `Retry-After` and problem details
`{ "code": "too_many_requests" }`; the login screen shows its message. Settings:
`RateLimiting:Enabled`, `AuthPerMinute`, `ResetCodesPer15Minutes`,
`RequestsPerMinute` (0 turns the global limit off). Tests turn limits off except
`RateLimitTests`.

### Whose address?

The browser talks to the web app, and the web app to the API, so the API must be
told who the browser is:

1. A proxy in front of the web app (the load balancer or TLS terminator in any real
   hosting) sets `X-Forwarded-For`.
2. With `TRUST_PROXY=true`, the web app passes the **last** entry of that header
   (the one its own proxy added, which a browser cannot fake) to the API.
3. The API accepts `X-Forwarded-For` only from addresses in
   `ForwardedHeaders:KnownNetworks` (private networks by default, plus loopback)
   and only one hop (`ForwardLimit` 1). From anywhere else the header is ignored.
4. A request from the web app that names no client (no `TRUST_PROXY`) gets no
   per-address limit, because everyone would share the web app's address and one
   limit would lock the whole platform out. Account lockout still applies.

So the API must never be reachable from the internet directly, only through the
web app; the go-live checklist covers this. The same client address is what
session records and the audit log store.

## 17.3 Response headers

| Where | Headers |
| --- | --- |
| API, every answer | `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`, and `Cache-Control: no-store` on `/api` (patient data must not sit in a cache); `Strict-Transport-Security` outside Development |
| Web app, every page | `Content-Security-Policy` (scripts, styles, images and connections from this site only; no framing; no plugins; forms post only to this site), `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy` (no camera, microphone, location or payment), `Strict-Transport-Security` in production |

Next.js adds small inline scripts to every page, so the policy allows inline
scripts but nothing from other sites ([ADR-0050](../decisions/0050-security-headers-and-content-security-policy.md)).
Moving to nonces is listed as later work.

## 17.4 What was already in place

| Protection | Since | Where |
| --- | --- | --- |
| Hospitals kept apart by EF filters and PostgreSQL row-level security | Stage 1 | [Chapter 9](09-tenancy-identity-and-sessions.md) |
| Server-side sessions with idle and absolute limits; HttpOnly, SameSite=Strict cookie | Stage 1 | Chapter 9 |
| Password length and block list; lockout after 5 wrong passwords; equal timing for unknown numbers | Stage 1–2 | Chapter 9, [ADR-0023](../decisions/0023-phone-login-and-password-policy.md) |
| Append-only audit log, with health details and clinical notes masked | Stage 2, 6 | [Chapter 10](10-accounts-patients-and-audit.md) |
| Hashed, single-use, short-lived reset codes, wiped from the outbox once sent | Stage 2, 7 | Chapter 15 |
| Management never sees clinical notes; reports never read visits | Stage 6, 8 | Chapters 14, 16 |
| The API runs as a role without superuser or `BYPASSRLS` | Stage 1 | Chapter 4 |

## 17.5 Tests

- `TwoStepLoginTests`: setup and a wrong code; recovery codes and logging out other
  devices; no session from a password alone; replayed codes refused; recovery codes
  once, in any case; challenges bound to hospital, platform and security stamp;
  lockout after 5 wrong codes; turning off with the password and by management;
  the platform owner's endpoints; a desk password reset turning a patient's off. Codes come from a test authenticator (`Totp`).
- `RateLimitTests`: the limit and `Retry-After`; a direct client's fake
  `X-Forwarded-For` ignored; clients through the web app counted separately; no
  limit for unattributed web-app traffic; health checks never limited; security
  headers.
- Browser (`two-step.spec.ts`): a doctor sets up two-step login from the account
  page, logs out, is asked for a code, a wrong code is refused, the right one
  signs in; management turns it off for a lost phone and the doctor is logged out.
