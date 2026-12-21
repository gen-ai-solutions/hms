# ADR-0029: Managers run only the departments assigned to them

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 3

## Context

The plan has managers and supervisors who run departments day to day. A large
hospital has several, each responsible for some departments, and one should not
change another's doctors' schedules.

## Decision

Management assigns manager accounts to departments (`department_managers`). For
schedules and time off, a manager may act only on doctors of their departments;
management may act on all. Doctor profiles and fees remain management's. The
check lives in one place (`DepartmentAccess`) used by every service, and lists
are filtered the same way so managers never see other departments' doctors.

## Consequences

- A manager with no departments sees no doctors until management assigns some.
- Front-desk work (Stage 4 and 5) is hospital-wide: a desk serves every
  department, so booking and check-in are not limited by this assignment.
