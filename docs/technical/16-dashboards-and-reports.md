# 16. Dashboards and reports

Stage 8 gives each role the numbers it needs to run its part of the work:

- **Management** sees the whole hospital: appointments, no-shows, waiting
  times, each doctor's workload and the fees collected, for any period up to a
  year, and can download the figures as a spreadsheet.
- **Managers** see the same report, limited to the departments they manage.
- **The platform owner** sees every hospital's usage against its plan, and which
  hospitals are close to a limit.

No report reads a visit record. Every figure comes from appointments, so reports
carry counts, times and money, never a diagnosis, a note or a prescription
([ADR-0044](../decisions/0044-reports-from-appointments-on-read.md)).

## 16.1 The pieces

| Piece | Where | What it does |
| --- | --- | --- |
| `ReportModels.cs` | `Application/Reports` | The records each report returns |
| `HospitalReportService` | `Application/Reports` | Period overview, today, CSV export, for management and managers |
| `PlatformReportService` | `Application/Reports` | The platform owner's usage report |
| `HospitalReportEndpoints` | `Api/Endpoints` | `/reports/overview`, `/reports/today`, `/reports/overview.csv` |
| `PlatformEndpoints` | `Api/Endpoints` | `/platform/reports/overview` |
| Reports page | `frontend/src/app/[hospital]/(app)/reports` | Today, the week ahead, the period's figures; the CSV route handler |
| Platform dashboard | `frontend/src/app/platform/(app)/dashboard` | Totals, hospitals near their limits, every hospital's usage |

There is no new table and no migration: reports are computed when they are
asked for, from the `appointments` table and its `(hospital_id, local_date)`
index.

## 16.2 The hospital report

`GET /api/v1/h/{slug}/reports/overview?from=2026-12-01&to=2026-12-31&departmentId=…`

| Rule | Why |
| --- | --- |
| The period defaults to the last 30 days, ending today in the hospital's time zone | The most common question is "how did the last month go?" |
| `from` after `to` is `400`; more than 366 days is `400` | A backwards period is a mistake; a year bounds the work one request can ask for |
| Days are the hospital's local calendar days (`local_date`) | A Monday clinic is Monday, whatever the server's clock says |
| A manager sees only their departments; naming another department is `403 not_your_department` | Same rule as the rest of the manager's work ([ADR-0029](../decisions/0029-managers-run-assigned-departments.md)) |
| Management sees every department and may narrow to one | |

### What is counted

The service loads one small row per appointment in the period (ids, date,
status, source, the check-in, start and finish times, the fee and its status)
and adds up in memory. A year at a busy hospital is tens of thousands of these
rows, which is fast to read and simple to reason about; if hospitals grow far
beyond that, the same shape can move into SQL `GROUP BY` queries without
changing the API.

| Figure | Meaning |
| --- | --- |
| `totals`, per day, per department, per doctor | Counts by status (booked, checked in, with the doctor, seen, cancelled, no-show) and by source (online, desk, walk-in) |
| `noShowRate` | No-shows ÷ (seen + no-shows): the share of appointments that were due to happen and were missed. Appointments still in the future do not lower it. `null` when nothing was due |
| `cancellationRate` | Cancelled ÷ all appointments in the period |
| `averageWaitMinutes` | From check-in to the doctor starting the consultation, over appointments that have both times |
| `averageConsultationMinutes` (per doctor) | From start to finish of the consultation |
| `uniquePatients` | Different patients with an appointment in the period |
| `newPatients` | Management: patients registered in the period. Manager: those of their departments' patients who were registered in the period |
| `fees.collected`, `fees.byMethod` | Fees marked paid, counted by **when they were taken** (`fee_settled_at`), so the total matches the cash drawer for those days, whatever the appointment's date |
| `fees.waived…` | Fees waived in the period, with the count |
| `fees.unpaid…` | Appointments in the period that were seen and are still unpaid |

Rates are numbers from 0 to 1 rounded to three places; the screens show them as
whole percentages. A figure with nothing to divide by is `null`, shown as a dash,
never as 0%, because "no data" and "none missed" are different answers.

### Today

`GET /reports/today` is the manager's morning view: per doctor, how many are
booked and still to arrive, waiting (checked in or with the doctor), seen, and
no-shows; the average wait so far and the longest current wait (shown in amber
from an hour); and, for the next seven days, how many appointments are booked
(cancellations left out). It uses the same department scope.

### The CSV export

`GET /reports/overview.csv` takes the same filters and returns one row per
doctor per day:

```
date,department,doctor,appointments,completed,no_shows,cancelled,walk_ins,average_wait_minutes,fees_paid
2026-12-21,"General Medicine","Dr Ayesha Malik",14,12,1,1,3,18,21000
```

- Text cells are quoted, and a cell starting with `=`, `+`, `-`, `@`, tab or
  carriage return gets a leading `'`, so a spreadsheet never runs a name as a
  formula ([ADR-0046](../decisions/0046-csv-exports-audited-and-formula-safe.md)).
- The file starts with a UTF-8 byte order mark, so Excel shows Urdu names
  correctly.
- Every export is written to the audit log as `Export` on `Report`, with the
  period, the department and the number of appointments it covered.
- The browser never calls the API directly, so the screen links to
  `/{slug}/reports/export`, a Next.js route handler that fetches the file with
  the hospital session and passes it through.

## 16.3 The platform report

`GET /api/v1/platform/reports/overview` (platform owner only) returns totals and
one row per hospital (removed hospitals left out):

| Field | Meaning |
| --- | --- |
| `appointmentsThisMonth` | Appointments in the hospital's current local calendar month, cancellations left out: exactly what the plan's monthly limit counts (Stage 4) |
| `activeStaff`, `activeDoctors` | Active management, manager and doctor accounts; active doctor accounts |
| `maxStaff`, `maxDoctors`, `maxMonthlyAppointments` | The plan's limits; `null` is no limit |
| `monthlyUsage` | Appointments ÷ monthly limit |
| `patients` | Patient records at the hospital |
| `lastLoginAt` | The most recent staff login: a hospital that stops logging in may need a call |

`nearLimits` lists hospitals at **80% or more** of any one limit, closest
first, so the owner can talk to a hospital about its plan before bookings or
new staff accounts are refused.

The platform owner is never in a hospital's scope, so these counts need the
**system** scope, which row-level security allows to read every hospital. The
service switches to it only after reading the hospital list, runs only grouped
counts (ids, dates and numbers, never a name, phone number or note), and does
not write anything ([ADR-0045](../decisions/0045-platform-usage-by-aggregate-system-queries.md)).

## 16.4 Edge cases

| Case | What happens |
| --- | --- |
| A period with no appointments | Every day is listed with zeros; rates and averages are `null` |
| An appointment moved across days | It counts on its current day |
| A walk-in | Counted as source `WalkIn`; its wait is measured the same way |
| An appointment checked in but not yet seen | Counts as waiting; its fee is not "owed" until it is seen |
| A fee paid days after the visit | In the money for the day it was paid, and in the visit's day for counts |
| A manager with no departments | Sees empty reports, not an error |
| A department renamed | Reports show its current name |
| A hospital in another time zone | Its month and days are its own; the platform report computes each hospital's month separately |
| A plan with no limit | Usage is `null` and the hospital is never "near" that limit |
| A name like `=HYPERLINK(…)` in the CSV | Written as text, never as a formula |

## 16.5 Tests

- Unit: CSV cell quoting and formula guarding; usage share and the "near limits"
  rule (`ReportRulesTests`).
- Integration (`ReportTests`): a real clinic day (booked, checked in, seen and
  paid in cash, cancelled) checked against every total; the manager's department
  scope and the `403`; period validation and empty periods; the CSV's rows and
  audit entry; the platform owner's usage, the near-limit list, and that no
  patient name reaches the platform report. `RoleAccessTests` checks who may
  open each report.
- Browser (`reports.spec.ts`): a walk-in paid in cash shows on today's view and
  in the period report; the CSV downloads; a backwards period shows its message;
  the platform owner opens the dashboard.
