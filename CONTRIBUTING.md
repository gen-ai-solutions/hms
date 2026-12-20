# Contributing to HMS

## How work is organised

The system is built in numbered stages (see the README). Each stage is one
branch and one pull request, reviewed and merged before the next stage starts.

- Branch names: `stage-<n>/<short-name>` (for example `stage-1/platform-and-hospitals`),
  or `fix/<short-name>` for fixes between stages.
- `main` is always releasable: CI must be green before anything merges.

## Documentation rule (every stage)

Every stage **must** update all three documents in the same pull request:

1. **Technical documentation** (`docs/technical/`): each new service, class
   that matters, API endpoint, table and pattern, explained in detail.
2. **Design decisions** (`docs/decisions/`): a new decision record for every
   significant choice (a library, a pattern, a structure, a trade-off), and
   updates to the status of any record it replaces.
3. **User manual** (`docs/user-manual/`): what each affected role can now do,
   step by step, replacing the "planned" outline for that feature.

The pull request template has a checklist for this. A reviewer should send a
stage back if its docs don't match the code.

## Commits

Small commits, each doing one thing, with a clear message in the
[Conventional Commits](https://www.conventionalcommits.org/) style:

```
feat(backend): add hospital entity and isolation filter

Why the change was needed and anything a reviewer should know.
```

Types used: `feat`, `fix`, `refactor`, `test`, `docs`, `build`, `ci`, `chore`.
Scopes used: `backend`, `frontend`, `db`, `docs`, or none for cross-cutting changes.

## Code standards

### Backend (C#)

- The build treats warnings as errors and enforces `.editorconfig`.
  Run `dotnet format Hms.slnx` before committing; CI runs it with `--verify-no-changes`.
- Dependencies point inward: `Api → Application/Infrastructure → Domain`.
  Domain references nothing; Application never references ASP.NET Core or EF Core.
- Package versions live only in `Directory.Packages.props`.
- Use `TimeProvider`, never `DateTime.Now`/`UtcNow`, so tests control time.
  Store times in UTC.
- Comment the *why* of tricky logic: hospital isolation, slot generation,
  double-booking protection, permission checks, status changes.

### Frontend (TypeScript)

- No visible text inline in components: add it to `src/i18n/messages/en.ts`.
- Use logical Tailwind classes (`ms-*`, `me-*`, `ps-*`, `text-start`) rather than
  `ml-*`/`left`, so layouts work right-to-left for Urdu.
- `npm run lint`, `npm run typecheck` and `npm test` must pass.

## Database changes

Every schema change is an EF Core migration, committed with the code that needs it:

```bash
dotnet tool restore
dotnet ef migrations add <Name> \
  --project backend/src/Hms.Infrastructure \
  --startup-project backend/src/Hms.Api \
  --output-dir Persistence/Migrations
```

A test fails if the model changes without a migration.

## Tests

- New behaviour comes with tests. Backend integration tests use a real
  PostgreSQL through Testcontainers, so Docker must be running.
- Use made-up data only. Never copy real patient data into tests, seeds or screenshots.

## Pull request checklist

The template in `.github/pull_request_template.md` lists it. In short: CI green,
docs updated (all three), migrations included, no secrets or real data.
