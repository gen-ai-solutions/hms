# ADR-0035: The waiting-room screen is public and shows token numbers only

- **Status:** Accepted
- **Date:** 2026-12-21
- **Stage:** 5

## Context

Hospitals put a screen in the waiting area so patients know when to go in. A
screen that needs a staff login is awkward to keep signed in on a television,
and anyone in the room can read it.

## Decision

`GET /api/v1/h/{hospital}/queue-board` and the page `/{hospital}/queue-board` are
public. They show, per doctor, the token being seen, the next three tokens and
how many are waiting. They never show patient names, record numbers, phone
numbers or reasons for the visit.

## Consequences

- Any browser can be the waiting-room screen with no account on it.
- Someone outside the hospital who knows the address can see how busy a doctor
  is. That is the same as walking into the waiting room, and reveals nothing
  about any patient.
- Calling a patient by name stays a person-to-person step at the door.
