# ADR-0024: An append-only audit log, written automatically on save

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 2

## Context

The plan asks for a record of who viewed or changed patient data, and management
must be able to search it. A log that relies on every developer remembering to
write an entry will have holes, and a log that anyone with database access can
edit proves nothing.

## Options considered

1. **Explicit calls in every service:** simple, but easy to forget, and the
   change and its entry can drift apart.
2. **Database triggers that copy every row change:** complete, but they cannot
   know who the user is or why, and they log noise.
3. **An EF Core save interceptor for changes, explicit calls for reads and
   account events, and a database trigger that only forbids edits.**

## Decision

Option 3. Records that matter implement `IAuditable`; `AuditSaveChangesInterceptor`
adds an entry with the changed fields (before and after) for each create, change
and delete, in the same transaction. Views and logins go through `IAuditLog`. The
`audit_log` table has a trigger that refuses `UPDATE`, `DELETE` and `TRUNCATE` for
every role, and the app role loses those rights. Secrets are never copied;
encrypted fields appear as `{"changed": true}`.

## Consequences

- New clinical records only need `IAuditable` to be audited.
- Changes made with `ExecuteUpdate` bypass the interceptor; such calls are kept
  for counters and session housekeeping only, never for patient data.
- The log grows without limit; Stage 9 documents archiving to cheaper storage.
- Correcting a wrong entry means adding a new one, never editing.
