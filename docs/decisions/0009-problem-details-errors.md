# ADR-0009: Problem details (RFC 9457) for every API error

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

The screens need to handle errors (validation failures, missing records,
forbidden actions, a slot just taken) in one consistent way. Errors must never
expose internal details such as stack traces or SQL, which would help an
attacker and could reveal patient data.

## Options considered

1. **A custom error JSON shape:** full control, but every client must learn it,
   and framework-generated errors (unknown route, unhandled exception) would
   use a different shape unless we replace them all.
2. **Problem details (RFC 9457):** an internet standard, built into ASP.NET
   Core, understood by many client libraries.

## Decision

Every error response is problem details with content type
`application/problem+json`: `AddProblemDetails()`, `UseExceptionHandler()` and
`UseStatusCodePages()` in `Program.cs`. Validation errors add an `errors`
object keyed by field.

## Why

- One shape for every error, including the framework's own, with no custom code.
- The response includes a `traceId`, so a user's error report can be matched to
  the exact server log entry.
- Unhandled exceptions become a generic `500` with no exception text.

## Consequences

- The frontend gets one error-handling helper (added with the first form in
  Stage 2) that reads `title`, `status` and `errors`.
- Business errors (for example "slot no longer available") use specific `type`
  URIs and status codes, documented in the API reference as they are added.
