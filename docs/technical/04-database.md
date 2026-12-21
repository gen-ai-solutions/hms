# 4. Database

## 4.1 Engine and access

| Item | Choice |
| --- | --- |
| Engine | PostgreSQL 17 (`postgres:17-alpine` locally and in tests) |
| Driver | Npgsql |
| ORM | Entity Framework Core 10 (`HmsDbContext`) |
| Naming | snake_case for tables, columns, keys and indexes (`EFCore.NamingConventions`) |
| Migrations history table | `__ef_migrations_history` |
| Ids | Version 7 GUIDs (`uuid` columns), created in the application |
| Times | `timestamptz`, stored in UTC |

Why PostgreSQL and EF Core: [ADR-0006](../decisions/0006-postgresql-and-ef-core.md).

## 4.2 Naming convention

C# names are PascalCase; the database uses snake_case so SQL reads naturally and
matches the plan:

| C# | PostgreSQL |
| --- | --- |
| `class PrescriptionItem` (table `PrescriptionItems`) | `prescription_items` |
| `AppointmentStatus` property | `appointment_status` column |
| primary key | `pk_prescription_items` |
| foreign key | `fk_prescription_items_visits_visit_id` |

No manual `[Column]` attributes are needed.

## 4.3 Migrations

Every schema change is a migration in `backend/src/Hms.Infrastructure/Persistence/Migrations/`,
reviewed like code.

```bash
dotnet tool restore     # once, installs dotnet-ef 10.0.16 from dotnet-tools.json

# Create a migration after changing the model
dotnet ef migrations add <Name> \
  --project backend/src/Hms.Infrastructure \
  --startup-project backend/src/Hms.Api \
  --output-dir Persistence/Migrations

# Apply to the local database (the API also does this on start in Development)
dotnet ef database update \
  --project backend/src/Hms.Infrastructure --startup-project backend/src/Hms.Api

# See the SQL a migration will run (for review or hosted deployments)
dotnet ef migrations script --idempotent \
  --project backend/src/Hms.Infrastructure --startup-project backend/src/Hms.Api
```

Safety nets:

- `MigrationTests.Model_has_no_changes_missing_from_migrations` fails if someone
  changes the model without adding a migration.
- `MigrationTests.Startup_applies_every_migration` proves a fresh database
  migrates cleanly.

How migrations are applied:

| Where | How |
| --- | --- |
| Local `dotnet run`, Docker Compose, integration tests | Automatically on start (`Database:ApplyMigrationsOnStartup = true`) |
| Hosted environments (Stage 9) | A separate deployment step (migration bundle or idempotent script) before new API instances start |

## 4.4 Current schema (Stage 7; Stage 8 adds no tables)

| Table | Purpose | Hospital-owned | Row-level security |
| --- | --- | --- | --- |
| `__ef_migrations_history` | Which migrations have been applied (EF Core) | | |
| `hospitals` | Customer hospitals: name, unique `slug`, `status`, `plan`, `limits_*` columns, `time_zone_id`, contact fields, timestamps; `xmin` as concurrency token | | |
| `departments` | Departments; unique `(hospital_id, name)`; `opening_hours` jsonb (null = the hospital's); `xmin` | yes | forced |
| `users` | Identity users plus `hospital_id`, `role`, `full_name`, `is_active`, `must_change_password`, `created_at`, `last_login_at`; unique `normalized_user_name`; index `(hospital_id, role)` | yes (null for the platform owner) | forced (platform rows visible in the platform scope) |
| `user_claims`, `user_logins`, `user_tokens` | Identity's supporting tables | via user | |
| `user_sessions` | Server-side sessions: user, hospital, created, last seen, absolute expiry, idle limit, revoked at and why, IP, user agent | holds no patient data | |
| `data_protection_keys` | Keys that encrypt session cookies and national ids, shared by all API instances | | |
| `patients` | Patient records: `medical_record_number` (unique per hospital), optional `user_id` and `is_account_holder` (unique per account when true), name, phone, email, `date_of_birth`, `sex`, `blood_group`, `allergies` (jsonb list), `no_known_allergies`, `emergency_contact` (jsonb), `national_id_encrypted`, `national_id_last4`, `receive_reminders`, timestamps, `xmin` | yes | forced |
| `password_reset_codes` | Hashed reset codes: user, created, expires, attempts, used at | yes | forced |
| `hospital_settings` | One per hospital: `opening_hours` jsonb, `cancellation_cutoff_minutes`, `booking_window_days`, `minimum_notice_minutes`, `send_reminders` (Stage 7), `xmin` | yes | forced |
| `holidays` | Closed dates; unique `(hospital_id, date)` | yes | forced |
| `department_managers` | Which managers run which departments; key `(department_id, user_id)` | yes | forced |
| `doctors` | Doctor profiles: unique `user_id`, `department_id`, specialty, qualifications, `registration_number` (unique per hospital), `consultation_fee` numeric(10,0), `slot_minutes`, `is_accepting_bookings`, bio, `schedule` jsonb, `xmin` | yes | forced |
| `time_off` | Doctor time off: `starts_at`, `ends_at` (UTC, end exclusive), `start_date`, `end_date`, `all_day`, reason, `status`, requested and decided by and when, note; index `(doctor_id, starts_at)` | yes | forced |
| `appointments` | Patient, doctor, department, `starts_at`, `ends_at` (UTC, end exclusive), `local_date`, `status`, `source`, `reason`, `fee` numeric(10,0), `fee_status`, booked by and at, cancelled by and at, `cancellation_reason`, `reschedule_count`, `token_number`, `checked_in_at` and `_by`, `consultation_started_at`, `completed_at`, `no_show_at`, `payment_method`, `receipt_number`, `fee_settled_at` and `_by`, `fee_note`, `xmin`; indexes `(hospital_id, local_date)`, `(doctor_id, starts_at)`, `(patient_id, starts_at)`; unique `(doctor_id, local_date, token_number)`, `(hospital_id, receipt_number)` and `ux_appointments_one_consultation_per_doctor`; exclusion constraints `ex_appointments_doctor_time` and `ex_appointments_patient_time` | yes | forced |
| `visits` | One per appointment (unique `appointment_id`): patient, doctor, `status` (Draft, Final), `vitals`, `diagnoses`, `prescription` and `addenda` as jsonb, complaint, clinical notes, advice, `follow_up_date` and note, created, updated, signed at and by, `xmin`; indexes `(patient_id, created_at)` and `(hospital_id, follow_up_date)` | yes | forced |
| `notifications` | The message outbox: kind, channel, recipient, subject, body, `is_sensitive`, patient, appointment and visit ids, `send_after`, `status`, `attempts`, `last_error`, created and sent times; index `ix_notifications_due` on `send_after` where pending | yes | forced |
| `hospital_counters` | Per-hospital running numbers: `(hospital_id, name)` key, `value` | yes | forced |
| `audit_log` | Identity column id, hospital (null for platform actions), time, user id, name and role at the time, action, record type and id, `details` (jsonb), IP, trace id. No foreign keys, so entries outlive what they describe | yes | forced (platform rows in the platform scope); append-only trigger |

Migrations: `InitialCreate` (empty baseline, Stage 0),
`AddHospitalsIdentityAndIsolation` (Stage 1), `AddPatientsAuditAndAccounts`
(Stage 2: patients, reset codes, counters, audit log, their row-level security, the append-only
trigger `audit_log_is_append_only()` and revoking `UPDATE`, `DELETE` and
`TRUNCATE` on `audit_log` from `hms_app`), `AddHospitalSetup` (Stage 3: settings,
holidays, department managers, doctors, time off, department hours, all with
row-level security), `AddAppointments` (Stage 4: the `btree_gist` extension,
appointments, its row-level security and two exclusion constraints), `AddClinicDay`
(Stage 5: the clinic-day columns and three unique indexes), `AddVisits` (Stage 6:
the visits table with row-level security), `AddNotifications` (Stage 7: the
outbox with row-level security, and `send_reminders`, on for existing hospitals).
Stage 8 adds no migration: reports read `appointments` through its existing
`(hospital_id, local_date)` index ([chapter 16](16-dashboards-and-reports.md)).

Roles: the API connects as `hms_app` (no superuser, no `BYPASSRLS`); migrations
run as the owner. See [chapter 9](09-tenancy-identity-and-sessions.md#94-second-lock-postgresql-row-level-security).

## 4.5 Planned tables

From the approved plan. Each is documented in detail (columns, types,
constraints, indexes) in the stage that creates it.

| Table | Stage | Main fields | Notes |
| --- | --- | --- | --- |

## 4.6 Hospital isolation

Two independent locks (EF Core query filter, PostgreSQL row-level security),
explained in [chapter 9](09-tenancy-identity-and-sessions.md). Every migration
that creates a hospital-owned table must call `EnableHospitalIsolation`.

## 4.7 Double booking (Stage 4)

Two exclusion constraints on `appointments` make PostgreSQL itself refuse a
second booking for the same doctor, or the same patient, at an overlapping time,
even when two requests arrive at the same moment:

```sql
EXCLUDE USING gist (doctor_id WITH =, tstzrange(starts_at, ends_at, '[)') WITH &&)
  WHERE (status NOT IN ('Cancelled','NoShow') AND source <> 'WalkIn')
```

The range is half-open, so back-to-back slots are fine. The API turns the
refusal into `409 slot_taken` or `409 patient_busy`
([chapter 12.4](12-booking.md#124-booking-a-time),
[ADR-0031](../decisions/0031-exclusion-constraints-against-double-booking.md)).

## 4.8 Local database access

```bash
docker compose exec db psql -U hms -d hms
```

Or connect any SQL client to `localhost:5432`, database `hms`, user `hms`,
password `hms_local_dev` (local development only).
