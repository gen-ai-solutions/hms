# ADR-0015: Docker Compose locally and GitHub Actions for CI

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

The plan asks for a one-command start and tests on every commit. Reviewers
should be able to run any stage without installing .NET or Node.js. The code is
on GitHub. Hosting is chosen later (Stage 9).

## Options considered

**Local start:** install-everything instructions; .NET Aspire (strong .NET
tooling, but adds an orchestration project and is .NET-centred); **Docker
Compose**.

**CI:** Azure DevOps, GitLab CI, **GitHub Actions** (built into where the code lives).

## Decision

- `docker-compose.yml` with three services: `db` (PostgreSQL 17), `api` and
  `web`, each built from its own multi-stage Dockerfile and running as a
  non-root user. Local credentials come from `.env` or safe defaults.
- `.github/workflows/ci.yml` with three jobs: backend, frontend, and a Docker
  Compose smoke test that runs after both pass.

## Why

- `docker compose up --build` needs only Docker, so anyone can run a stage.
- The same Dockerfiles become the deployable images later; the smoke test proves
  they work on every change.
- GitHub Actions needs no extra service or account, has Docker on its runners
  (needed for Testcontainers), and shows results on each pull request.
- Splitting jobs gives clear failure messages and runs backend and frontend in
  parallel.

## Consequences

- Images do not hard-code a hosting provider; Stage 9 picks hosting and adds a
  deployment workflow.
- Docker image builds in CI take about a minute; acceptable for the value of
  testing the real images.
- A repository admin should make the three checks required for merging into
  `main` (branch protection).
