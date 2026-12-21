# ADR-0051: Backups are pg_dump files, proven by monthly restore drills

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 9

## Context

Hosting is not chosen yet. Whatever it is, the owner needs a way to back up and
restore that works on a single server and on a managed database, and confidence
that restores work.

## Decision

- `ops/backup/backup.sh` makes a custom-format `pg_dump` as the database owner,
  checks it can be listed, writes a SHA-256 file and removes old backups.
- `ops/backup/restore.sh` restores only into an empty database, re-applies the API
  role's rights and keeps the audit log append-only.
- A restore drill once a month is part of the go-live checklist.
- Managed hosting's point-in-time recovery is used in addition, not instead.

## Consequences

- One portable method, independent of the hosting chosen later.
- A dump is a full copy of every hospital's patient data: it must be stored
  encrypted, off the server, with very limited access.
- Restoring cannot overwrite live data by mistake.
