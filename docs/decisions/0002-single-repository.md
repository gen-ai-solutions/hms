# ADR-0002: Keep backend and frontend in one repository

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

HMS has a .NET API and a Next.js web app. They could live in one repository or
in two. The project owner asked which is better. Most stages change both sides
at once (a new endpoint and the screen that uses it), and each stage is reviewed
as one unit.

## Options considered

1. **Two repositories (backend, frontend):** independent histories and access
   control; suits separate teams with separate release schedules. But one
   feature becomes two pull requests that must be merged in the right order,
   local setup needs two checkouts, and docs and CI are split.
2. **One repository with `backend/` and `frontend/` folders:** one pull request
   per feature, one CI pipeline, one `docker compose up`, one set of docs.

## Decision

One repository, with `backend/` and `frontend/` as separate top-level folders
that each build on their own.

## Why

- A stage is reviewed in one sitting, as one pull request, which is how the
  project owner wants to work.
- The full system starts with one command, and the CI smoke test checks the two
  sides work together on every change.
- The three documents cover the whole system and stay next to all the code.
- There is one team and one release schedule.

## Consequences

- CI runs backend and frontend jobs side by side; a change to one side still
  runs both (cheap at this size).
- Because each side builds independently (its own Dockerfile, its own package
  manager), either can move to its own repository later if a separate team
  takes it over.
