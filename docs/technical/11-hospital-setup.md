# 11. Hospital setup: hours, departments, doctors, schedules and time off

Stage 3 lets a hospital describe itself well enough for booking (Stage 4) to
work out free slots. Decisions: [ADR-0028](../decisions/0028-weekly-hours-as-local-times.md),
[ADR-0029](../decisions/0029-managers-run-assigned-departments.md),
[ADR-0030](../decisions/0030-time-off-as-instants.md).

## 11.1 What is set up, and by whom

| Item | Set by | Read by |
| --- | --- | --- |
| Hospital settings: opening hours, cancellation cut-off, booking window, minimum notice | Management | All staff |
| Holidays (whole hospital closed) | Management | All staff (booking skips them) |
| Departments: name, description, own hours, managers | Management | All staff; the public sees active ones |
| Doctor profiles: account, department, specialty, qualifications, PMDC number, fee, appointment length, taking bookings, bio | Management | The doctor, managers of the department, the public (if taking bookings) |
| Weekly schedule | Management, managers of the doctor's department | The doctor, the public |
| Time off | Requested by the doctor or entered by a manager; decided by a manager of the department or management | The doctor, managers, management |

## 11.2 Weekly hours

Hours (a hospital's, a department's, a doctor's sessions) are lists of
`{ day, start, end }` in the hospital's **local wall-clock time**, for example
Monday 09:00 to 13:00 and Monday 17:00 to 21:00 for a split clinic
([ADR-0028](../decisions/0028-weekly-hours-as-local-times.md)). `WeeklyHours.Validate`:

- sorts them Monday first, then by start time;
- refuses an end before or equal to the start (overnight periods are split at
  midnight);
- refuses overlapping periods on the same day (touching is fine: 09:00 to 13:00
  and 13:00 to 15:00);
- allows at most four periods a day.

Opening hours are a limit. A doctor's session must lie inside **one** open period
of the department's hours, or of the hospital's if the department set none, or
anywhere if neither did. A session across a lunch break is refused. Changing a
department's or the hospital's hours is refused (`422 schedules_outside_hours`)
while it would leave a doctor's session outside them, so slots are never offered
while the hospital is closed.

A session must fit at least one appointment, and the appointment length cannot
be raised above the shortest session.

## 11.3 Settings and holidays

`hospital_settings` has one row per hospital, created with the defaults the
first time it is read (two parallel first reads are handled):

| Setting | Default | Range | Used by |
| --- | --- | --- | --- |
| `cancellationCutoffMinutes` | 120 (the plan's 2 hours) | 0 to 7 days | Patients cancelling or moving (Stage 4) |
| `bookingWindowDays` | 30 | 1 to 365 | How far ahead patients may book |
| `minimumNoticeMinutes` | 60 | 0 to 7 days | The latest a patient may book before a slot (the desk can book later) |
| `openingHours` | none | weekly hours | The limit above |

Holidays are single dates, one per date (`409 holiday_exists`), from yesterday
onwards (a date one day back is allowed for time zones ahead of UTC).

## 11.4 Departments and managers

Names are unique in the hospital, ignoring case (`409 department_exists`). A
department cannot be closed while one of its doctors takes bookings
(`422 department_has_doctors`): move the doctor or stop their bookings first.
Closed departments disappear from the public list.

Management ticks which **manager** accounts run each department
(`department_managers`). Only active manager accounts can be chosen. A manager
then sees and runs the schedules and time off of those departments' doctors only
([ADR-0029](../decisions/0029-managers-run-assigned-departments.md));
`DepartmentAccess` applies this in every service and answers
`403 not_your_department` otherwise. Management runs every department.

## 11.5 Doctor profiles

A profile belongs to one account with the Doctor role (one profile per account).
Management either picks an existing doctor account without a profile, or enters
a name and phone number and the account is created in the same transaction
with a temporary password (shown once), exactly as in Stage 2.

| Field | Rule |
| --- | --- |
| Department | An active department |
| Specialty | 2 to 100 characters |
| PMDC registration number | 3 to 30 letters, digits, `-` or `/`; stored in capitals; unique in the hospital (`409 registration_exists`) |
| Consultation fee | Whole rupees, 0 to 1,000,000 (paid at the desk in Stage 5) |
| Appointment length | 5 to 120 minutes in steps of 5; default 15 |
| Taking bookings | When off, the doctor is hidden from patients but keeps the schedule |

The plan's `maxDoctors` counts doctors whose account is active
(`422 doctor_limit_reached`), also when an account is enabled again. A doctor
with a profile keeps the Doctor role (`422 has_doctor_profile` on a role change).
A doctor disappears from the public list when bookings are off, the account is
disabled or the department is closed.

## 11.6 Time off

Doctors request time off for whole days (first and last day) or for part of a
day (a start and an end time). The hospital's time zone turns these into
instants ([ADR-0030](../decisions/0030-time-off-as-instants.md)): whole days run
from local midnight of the first day to local midnight after the last day. A time
that does not exist because of a daylight-saving change is refused.

| State | Comes from | Next |
| --- | --- | --- |
| `Requested` | The doctor | `Approved`, `Declined` (manager of the department or management), `Cancelled` (the doctor) |
| `Approved` | A decision, or entered directly by a manager | `Cancelled` while it has not ended |
| `Declined`, `Cancelled` | | Final |

Rules: the end after the start, at most a year at a time, not wholly in the past,
no overlap with another requested or approved period of the same doctor
(`409 time_off_overlaps`), each request decided once
(`422 time_off_already_decided`). Approved time off removes the doctor's slots
in Stage 4, which also lists appointments already booked inside it for the desk
to move.

## 11.7 Screens

| Path | Who | What |
| --- | --- | --- |
| `/{hospital}/setup` | Management | Opening hours, booking rules, holidays |
| `/{hospital}/departments` (+ `/new`, `/{id}`) | Management | Departments, their hours and managers, close and reopen |
| `/{hospital}/doctors` (+ `/new`, `/{id}`) | Management, managers | Doctors; profile (management), weekly schedule, time off |
| `/{hospital}/time-off` | Management, managers | Waiting requests to approve or decline, and agreed time off |
| `/{hospital}/my-schedule` | Doctors | Own profile, weekly schedule, requesting and cancelling time off |
| `/{hospital}` | Everyone | Now also lists doctors taking bookings |

The hours editor (`HoursEditor`) keeps rows in the browser and sends them as JSON
in one hidden field; a new row copies the previous row's times onto the next day,
so a week is quick to fill.
