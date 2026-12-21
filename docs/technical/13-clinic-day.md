# 13. The clinic day

Stage 5 runs the outpatient day: patients arrive and are checked in with a token,
wait in arrival order, are called by the doctor, and pay at the desk. Walk-ins
join the same queue. It builds on appointments from [chapter 12](12-booking.md).

## 13.1 The pieces

| Piece | Where | What it does |
| --- | --- | --- |
| `Appointment` (more methods and fields) | `Domain/Appointments/Appointment.cs` | `CheckIn`, `UndoCheckIn`, `StartConsultation`, `Complete`, `MarkNoShow`, `RecordPayment`, `WaiveFee`, the `WalkIn` factory, and `EnsureCanMove`/`EnsureFeeCanBeSettled` to check before acting |
| `PaymentMethod` | same file | Cash, Card, BankTransfer, MobileWallet |
| `ClinicDay` | `Application/Clinic/ClinicDay.cs` | Token and receipt numbers; building one doctor's day |
| `ClinicDeskService` | `Application/Clinic/ClinicDeskService.cs` | The desk: check-in, undo, walk-ins, no-shows, fees, today's queues, the waiting-room board |
| `DoctorDayService` | `Application/Clinic/DoctorDayService.cs` | The doctor: my day, call next, call out of turn, finish |
| Migration `AddClinicDay` | Infrastructure | New columns and three unique indexes |
| `HospitalClinicEndpoints` | Api | All Stage 5 endpoints ([API 3.12](03-api-reference.md#312-the-clinic-day-stage-5)) |

## 13.2 Statuses on the day

```
Booked ──check in──▶ Checked in ──call──▶ In consultation ──finish──▶ Completed
  │  ▲                  │
  │  └──undo check-in───┤
  │                     └──cancel ("left before being seen")──▶ Cancelled
  ├──cancel──▶ Cancelled
  └──no-show (after the time has ended)──▶ No-show
Walk-in ─────────────▶ Checked in
```

Every move goes through `AppointmentTransitions`; anything else is
`422 invalid_status_change`. Undo is for a check-in made by mistake (wrong
patient or doctor) and only before the doctor calls the patient. A walk-in has
no booking to go back to (`422 walk_in_undo`), so it is cancelled instead.

## 13.3 Tokens and the queue

At check-in the patient gets the next token for **that doctor on that day**,
from the hospital's atomic counter (`hospital_counters`, name
`token:{doctor}:{yyyyMMdd}`). Two desks checking patients in at the same moment
always get different numbers, and a unique index on
`(doctor_id, local_date, token_number)` backs that up. Tokens are never reused:
after an undo the patient gets a new number, so a number already called out
cannot belong to two people ([ADR-0034](../decisions/0034-tokens-per-doctor-per-day.md)).

The queue is the doctor's checked-in patients **in token order**, which is
arrival order, as the plan requires. The booking time does not change the order;
a patient who arrives late for a 09:00 slot waits behind those who came on time.

- **Call next** (`POST /me/doctor/queue/next`) takes the lowest waiting token.
- **Call now** (`POST /me/doctor/appointments/{id}/start`) calls one patient out
  of turn, for an emergency or an elderly patient. The others keep their order.
- **One at a time:** a doctor cannot call anyone while a patient is in
  consultation (`409 finish_current_first`). A partial unique index
  (`ux_appointments_one_consultation_per_doctor`, on `doctor_id` where status is
  `InConsultation`) enforces this in the database too, so two tabs pressing
  "Call next" together cannot both succeed.
- **Finish** (`POST /me/doctor/appointments/{id}/complete`) ends the
  consultation. Stage 6 adds the visit record to this step.
- `peopleAhead` on every checked-in appointment counts the waiting patients with
  a lower token for the same doctor and day. Patients see it on their phones.

Check-in is only for appointments on the hospital's today (`422 not_today`). A
patient can be checked in early or late on the day; the queue decides when they
are seen.

## 13.4 Walk-ins

`POST /desk/walk-ins` adds a patient straight to a doctor's queue today with the
next token. It is an appointment with `source = WalkIn` and status `CheckedIn`;
`starts_at` is the arrival time and `ends_at` one slot length later (for
reports). Walk-ins are left out of the no-double-booking constraints, so they
never take a slot from someone who booked ([ADR-0031](../decisions/0031-exclusion-constraints-against-double-booking.md)).

A walk-in is refused when:

| Code | Why |
| --- | --- |
| `422 hospital_closed` | Today is a holiday |
| `422 doctor_not_working_today` | The doctor has no session on today's weekday |
| `422 doctor_away` | The doctor is on approved time off right now |
| `422 doctor_not_bookable` | The doctor is not taking patients |
| `409 already_booked_that_day` | The patient already has an appointment with this doctor today: check that one in |
| `422 monthly_limit_reached` | The plan's monthly appointments, which count walk-ins too |

## 13.5 Fees

The fee is copied from the doctor when the appointment is made. The desk then
either records a payment or waives the fee, once:

- **Payment** (`POST /desk/appointments/{id}/payment`, or `payWith` at check-in
  or walk-in): the method and the next receipt number, `RCT-000001` and on, from
  the hospital's counter. Receipt numbers are unique per hospital.
- **Waive** (`POST /desk/appointments/{id}/waive-fee`): a reason is required
  (for example "hospital staff" or "follow-up at no charge").
- Refusals: `422 fee_already_settled` (paid or
  waived already), `422 appointment_closed` (cancelled or no-show). The checks run
  **before** a receipt number is taken, so a refused payment leaves no gap in the
  receipts.

HMS records fees taken at the counter; it does not process card payments or
hold money ([ADR-0036](../decisions/0036-fees-recorded-not-processed.md)).
Money taken at the desk shows in the Stage 8 reports ([chapter 16](16-dashboards-and-reports.md)), counted by the day it was paid. Refunds are not handled in HMS yet.

## 13.6 No-shows

`POST /desk/appointments/{id}/no-show` is accepted only once the appointment's
time has ended (`422 too_early_for_no_show`), so nobody is marked early.
`POST /desk/no-shows` marks every booked appointment of today whose time has
ended, in one go, for the end of the day; patients already checked in are left
alone. A no-show frees the time (it no longer counts in the exclusion
constraint) and has no fee to take.

## 13.7 Screens

| Path | Who | What |
| --- | --- | --- |
| `/{hospital}/desk` | Desk | The day list gains Check in (with "fee now"), Take payment, Waive fee, Undo check-in, Did not come, Left, and "Mark the rest as not coming" |
| `/{hospital}/desk/queues` | Desk | Each doctor: now seeing, waiting in token order with minutes waited, not arrived, seen, average wait. Refreshes every 30 seconds |
| `/{hospital}/desk/patients/{id}` | Desk | "Add to today's queue" for a walk-in |
| `/{hospital}/clinic` | Doctor | My day: Call next patient, Finish consultation, Call now, not arrived, seen. Refreshes every 20 seconds |
| `/{hospital}/appointments` | Patient | Token and "N ahead of you" while waiting |
| `/{hospital}/queue-board` | Public | The waiting-room screen: per doctor, now seeing, next three tokens and how many wait; `?departmentId=` for one department. Refreshes every 15 seconds |

`AutoRefresh` is a small client component that calls `router.refresh()` on a
timer, which re-reads the page on the server without reloading it.

## 13.8 The waiting-room screen and privacy

`GET /queue-board` is public so a television in the waiting area needs no
login. It returns doctors' names (already public) and token numbers only, never
patient names, record numbers or reasons ([ADR-0035](../decisions/0035-public-queue-board-tokens-only.md)).
A test checks that no patient name or MRN appears in its answer.
