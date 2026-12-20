# ADR-0003: C# on .NET 10 LTS with ASP.NET Core for the backend

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

The backend holds every business rule and patient record for many hospitals,
so it must be reliable, fast, secure and supported for years. The approved
plan (20 December 2026) chose .NET for the server. .NET 11 was released in
November 2026 as a short-term support (STS) release; .NET 10 (November 2025) is
the current long-term support (LTS) release.

## Options considered

1. **.NET 11 (STS):** newest features, but supported for only 24 months; we
   would have to upgrade during or soon after go-live.
2. **.NET 10 (LTS):** supported until November 2028; mature libraries (EF Core,
   Npgsql, Hangfire) all have stable 10.x releases.
3. **Another language (Node.js, Python, Java):** considered during planning;
   .NET was chosen for strong typing, performance, built-in identity and
   OpenAPI support, and long support windows.

## Decision

C# on .NET 10 LTS, ASP.NET Core for HTTP. Microsoft packages are pinned to the
10.0.x line. `global.json` requires SDK 10.0.100 or a later 10.0 feature band.

## Why

- A hospital system should run on a supported runtime without a forced upgrade
  near go-live; LTS gives three years of security fixes.
- ASP.NET Core Identity covers the plan's phone-number-and-password login,
  lockout and two-step login.
- Built-in OpenAPI generation documents the API automatically.
- `Microsoft.Extensions.AI` lets later AI features be called from the same codebase.

## Consequences

- We take .NET 10 patch updates regularly (10.0.x) and plan the move to the next
  LTS (.NET 12, expected November 2027) as its own piece of work.
- Packages whose newest major version targets .NET 11 are held at their latest
  10.x release.
