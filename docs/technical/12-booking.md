# 12. Booking

Stage 4 lets patients book, move and cancel appointments online, and lets the
front desk do the same for anyone, including people with no account. It builds
on the hours, schedules, holidays and time off from [chapter 11](11-hospital-setup.md).

## 12.1 The pieces

| Piece | Where | What it does |
| --- | --- | --- |
| `Appointment` | `Domain/Appointments/Appointment.cs` | One patient with one doctor at one time; status, source, fee, reason, cancel reason, how often it was moved |
| `AppointmentTransitions` | same file | The one table of allowed status changes |
| `SlotCalculator` | `Domain/Scheduling/SlotCalculator.cs` | A pure function: schedule + slot length + dates + zone + holidays + busy spans + earliest time → free slots |
| `BookingEngine` | `Application/Booking/BookingEngine.cs` | Loads what the calculator needs, checks a chosen time, applies the plan's monthly limit, turns appointments into screen models |
| `PatientBookingService` | `Application/Booking/PatientBookingService.cs` | A signed-in patient booking for themselves or their family |
| `DeskService` | `Application/Booking/DeskService.cs` | The front desk: day list, patient search and registration, booking, moving, cancelling, password reset in person, items needing attention |
| `AppointmentConfiguration` + migration `AddAppointments` | Infrastructure | The table, its indexes, row-level security and the two exclusion constraints |
| `HospitalBookingEndpoints` | Api | All Stage 4 endpoints ([API 3.11](03-api-reference.md#311-booking-stage-4)) |

## 12.2 Statuses

```
Booked → Checked in → In consultation → Completed
   ↘ Cancelled, No-show        ↘ Cancelled (left before being seen)
```

`AppointmentTransitions` holds the allowed moves; `Appointment.Move` refuses
anything else with `422 invalid_status_change`. Stage 4 uses Booked and
Cancelled; Stage 5 adds the rest. Cancelled and No-show appointments no longer
hold the doctor's time ([ADR-0031](../decisions/0031-exclusion-constraints-against-double-booking.md)).

`source` records how it was made: `Online` (the patient), `Desk` (staff), or
`WalkIn` (Stage 5, a queue entry without a slot). The fee is copied from the
doctor's profile at booking, so a later fee change does not alter booked
appointments. A free doctor (fee 0) is marked `Waived` at once; otherwise the fee
is `Unpaid` until the desk takes it (Stage 5).

## 12.3 Free slots

`SlotCalculator.FreeSlots` is pure and has no database access, so every rule is
unit tested on its own ([ADR-0032](../decisions/0032-free-slots-as-a-pure-function.md)):

1. For each local date in the range, skip it if it is a holiday.
2. Take the doctor's sessions for that weekday. Step through each one by the
   slot length. A last slot that would run past the session end is dropped.
3. Turn each local start into an instant in the hospital's zone. A local time
   skipped by a daylight-saving change is skipped; the end is the start plus the
   slot length, so a slot crossing a change is the right real length.
4. Drop any slot that overlaps a busy span (approved time off, or an active
   appointment that is not a walk-in), or starts before the earliest allowed time.

What is busy, and what "earliest" means:

| Input | Patient | Desk |
| --- | --- | --- |
| Earliest start | Now + minimum notice (default 60 minutes) | Now |
| Last day | Today + booking window (default 30 days) | Today + 90 days |
| Time off | Approved only. A request still waiting does not hide slots, because it may be declined | Same |
| Walk-ins | Ignored: they wait in the queue and do not take a slot | Same |

One query covers at most 14 days (`days`, default 7). Days past the window come
back empty rather than as an error, so screens can page week by week.

The doctor must be bookable: taking bookings, with an active account, in an open
department. Otherwise `422 doctor_not_bookable` and no slots.

## 12.4 Booking a time

`RequireFreeSlotAsync` explains the first problem it finds:

| Code | Status | Meaning |
| --- | --- | --- |
| `slot_in_past` | 422 | The time has passed |
| `outside_booking_window` | 422 | Too far ahead |
| `too_short_notice` | 422 | Online only: less than the minimum notice |
| `slot_not_available` | 409 | Not a free slot: off the grid, taken, on time off or a holiday |

Then the service checks the patient's own rules and saves:

| Code | Status | Who | Meaning |
| --- | --- | --- | --- |
| `already_booked_that_day` | 409 | Everyone | One active appointment per patient, doctor and local day |
| `too_many_upcoming` | 422 | Patients online | At most 5 upcoming appointments per patient record |
| `monthly_limit_reached` | 422 | Everyone | The plan's appointments per local calendar month |
| `slot_taken` | 409 | Everyone | Someone else took the slot between the check and the save |
| `patient_busy` | 409 | Everyone | This patient already has another appointment at an overlapping time |

The last two come from the database itself. Two exclusion constraints on
`appointments`, using the `btree_gist` extension:

```sql
EXCLUDE USING gist (doctor_id WITH =, tstzrange(starts_at, ends_at, '[)') WITH &&)
  WHERE (status NOT IN ('Cancelled','NoShow') AND source <> 'WalkIn')
-- and the same with patient_id
```

The range is half-open (`[)`), so back-to-back slots do not clash. When two
requests race for one slot, PostgreSQL lets one in and refuses the other with
error `23P01`; `AppExceptionHandler` maps it to `409 slot_taken` or, for the
patient constraint, `409 patient_busy`. Under heavy contention PostgreSQL can
also abort one side with a deadlock (`40P01`) or a serialization failure
(`40001`); those become `409 concurrent_update`, so the caller is asked to try
again, never shown a server error. Npgsql may wrap these in an
`InvalidOperationException` (its retry wrapper), which the handler unwraps.

## 12.5 Moving and cancelling

| Action | Patient | Desk |
| --- | --- | --- |
| Cancel | Only while `Booked` and before the cut-off (default 2 hours before); reason optional | Any `Booked` or `CheckedIn` appointment; a reason is required |
| Move | Only while `Booked` and before the cut-off; the new time follows the online rules | Any `Booked` appointment; desk rules (no minimum notice, 90 days) |
| After the cut-off | `422 too_late_to_change`: the screen says to call the desk | |
| Other refusals | `422 cannot_reschedule` (not booked, or already started), `422 same_time` | Same |

A move keeps the same appointment (its id, reason and history) and counts it in
`reschedule_count`. The current time does not block itself: the slot search
ignores the appointment being moved. `patientCanChange` in every answer tells
screens whether to show the patient's buttons.

## 12.6 The front desk

The desk policy covers managers and management. Unlike schedules, the desk works
across the whole hospital, because one counter usually serves every department
([ADR-0033](../decisions/0033-desk-and-online-booking-rules.md)).

- **Day list** `GET /desk/appointments?date=&doctorId=&departmentId=&status=`,
  in time order, today by default.
- **Needs attention** `GET /desk/attention`: upcoming booked appointments whose
  doctor has approved time off, that fall on a holiday added later, or whose
  doctor stopped taking bookings. Nothing is moved automatically: the desk calls
  the patient and moves or cancels.
- **Patients:** search by name, the last 10 digits of a phone number, or the MRN
  (at least 3 characters). Register a walk-in with no account (name, phone, date
  of birth, sex; email optional). `409 patient_exists` if a record with the same
  name, phone and date of birth is already there, so duplicates are not created
  by mistake. Opening a record is logged as a view in the audit log.
- **Online access in person:** `POST /desk/patients/{id}/online-access` creates a
  patient login for a record the desk registered, on the same record (same MRN
  and appointments), and returns a temporary password to hand over, which must
  be changed at first login. `409 patient_has_login` if the record already has a
  login or belongs to a family account; `409 phone_registered` if the phone
  number already has a login. Online sign-up never attaches itself to an existing
  record ([ADR-0033](../decisions/0033-desk-and-online-booking-rules.md)).
- **Password in person:** `POST /desk/patients/{id}/reset-password` gives the
  record's account a new temporary password (shown once) and logs it out
  everywhere; `422 no_patient_account` if the record has no account. This covers
  patients until text messages arrive in Stage 7.

## 12.7 Data

`appointments`: `id`, `hospital_id`, `patient_id`, `doctor_id`, `department_id`,
`starts_at`, `ends_at` (UTC, end exclusive), `local_date` (the hospital's date,
for day lists and the one-per-day rule), `status`, `source`, `reason` (up to 300
characters), `fee` numeric(10,0), `fee_status`, `booked_by`, `booked_at`,
`cancelled_by`, `cancelled_at`, `cancellation_reason`, `reschedule_count`,
`xmin`. Indexes on `(hospital_id, local_date)`, `(doctor_id, starts_at)` and
`(patient_id, starts_at)`. Row-level security is forced, like every hospital
table, and every change is written to the audit log.

## 12.8 Screens

| Path | Who | What |
| --- | --- | --- |
| `/{hospital}/book` | Patient | Choose a doctor (department filter, search) |
| `/{hospital}/book/{doctorId}` | Patient | A week of free slots (Earlier/Later), who it is for (self or family), reason; with `?reschedule=` it moves an appointment |
| `/{hospital}/appointments` | Patient | Upcoming and past, with Change time and Cancel while allowed |
| `/{hospital}/desk` | Desk | Today's list by doctor and status, needs-attention list |
| `/{hospital}/desk/patients` | Desk | Search and register |
| `/{hospital}/desk/patients/{id}` | Desk | Details, appointments, book, cancel with reason, password reset, online access |
| `/{hospital}/desk/book` | Desk | Slots for a patient and doctor; also moves (`?reschedule=`) |

`components/hospital/SlotPicker` shows slots as a radio group grouped by day, so
it works without JavaScript and on a phone. The booking rules (cut-off, window,
notice) come from the public `GET /booking-rules` so the patient sees them before
choosing. Server actions are in `app/[hospital]/booking-actions.ts`.
