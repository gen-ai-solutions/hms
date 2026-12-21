# ADR-0046: CSV exports are audited and safe to open in a spreadsheet

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 8

## Context

Management wants report figures in a spreadsheet. A file leaves the system's
access control the moment it is downloaded, and a CSV opened in Excel runs any
cell that starts with `=`, `+`, `-` or `@` as a formula (CSV injection). Doctor
and department names are typed by staff.

## Decision

- Exports are CSV (one row per doctor per day), not a spreadsheet library's
  format, so there is no extra dependency.
- Every text cell is quoted, and a cell that starts with `=`, `+`, `-`, `@`, tab
  or carriage return gets a leading apostrophe.
- The file starts with a UTF-8 byte order mark so Urdu names open correctly.
- Each export writes an `Export` entry to the audit log with the period,
  department and row count.

## Consequences

- A hostile or mistyped name shows as text, never runs.
- Management can see who exported what, and when, in the audit log.
- Exports contain only report figures, so a lost file exposes counts and fees,
  not patients.
