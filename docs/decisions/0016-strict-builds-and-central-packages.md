# ADR-0016: Strict builds and central package management

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

With several .NET projects and many stages ahead, small problems (a possible
null reference, an inconsistent style, two projects on different versions of
the same package) pile up quickly if they are allowed to.

## Options considered

1. **Defaults:** warnings shown but ignored; each project sets its own package
   versions.
2. **Strict shared settings:** one `Directory.Build.props` with nullable
   reference types, recommended analyzers and warnings as errors; one
   `Directory.Packages.props` holding every package version; `.editorconfig`
   enforced in the build and checked by `dotnet format` in CI.

## Decision

Option 2.

## Why

- Nullable reference types plus warnings-as-errors stop a whole class of
  null-reference crashes at compile time.
- Analyzer warnings (security, reliability, performance) are fixed when they
  appear instead of becoming a backlog.
- One place for package versions means every project uses the same EF Core,
  and upgrades are a one-line change reviewed in one diff.
- Formatting is never a review topic: the build and CI enforce it.

## Consequences

- Occasionally a rule must be relaxed deliberately; that is done in the
  narrowest place (for example `CA1707` only in test projects, where test names
  use underscores; generated migrations are exempt from style rules) with a
  comment saying why.
- The frontend follows the same idea with TypeScript `strict`, ESLint and a
  lockfile (`package-lock.json`) installed with `npm ci`.
