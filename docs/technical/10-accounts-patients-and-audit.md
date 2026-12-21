# 10. Accounts, patient records and the audit log

Stage 2 adds every kind of login inside a hospital, the patient record, and the
audit log. This chapter explains how each part works and why. The decisions are
recorded in [ADR-0024](../decisions/0024-audit-log.md) to
[ADR-0027](../decisions/0027-reset-codes-before-messaging.md).

## 10.1 Who has an account

| Role | Created by | First password | Lands on |
| --- | --- | --- | --- |
| Platform owner | Seeded at startup from configuration | From configuration | `/platform/hospitals` |
| Management | The platform owner (first account) or another management user | Temporary, shown once | `/{hospital}/home` after choosing a password |
| Manager, doctor | Management | Temporary, shown once | `/{hospital}/home` after choosing a password |
| Patient | The patient, through sign-up | Their own | `/{hospital}/home` |

The login is the phone number. Every number is turned into E.164
(`+923001234567`) before it is used, so `0300 1234567`, `0300-1234567`,
`923001234567` and `+92 300 1234567` are the same account. A phone number can
have one account per hospital and separate accounts at several hospitals
(user name `{hospital id}:{E.164}`, see [chapter 9](09-tenancy-identity-and-sessions.md)).

## 10.2 Sign-up

`POST /api/v1/h/{hospital}/auth/register` (`PatientRegistrationService`):

1. Checks that date of birth and sex are present, and that the phone is a
   Pakistani mobile number (`PhoneNumber.ParseMobile`).
2. Opens a database transaction.
3. Creates the login with ASP.NET Core Identity (password rules from chapter 9).
   A number already registered at this hospital fails with `409 phone_registered`.
4. Takes the next medical record number from the hospital's counter.
5. Creates the patient record, marked as the account holder.
6. Commits. If anything failed, nothing is kept: no login without a record and
   no used-up record number.
7. The endpoint then logs the new patient in, so they land signed in.

## 10.3 Medical record numbers and hospital counters

Each hospital numbers its patients `MRN-000001`, `MRN-000002`, and so on.
`HospitalCounters.NextAsync` runs one statement:

```sql
INSERT INTO hospital_counters (hospital_id, name, value) VALUES (@hospital, 'medical_record_number', 1)
ON CONFLICT (hospital_id, name) DO UPDATE SET value = hospital_counters.value + 1
RETURNING value;
```

The update locks the counter row, so two sign-ups at the same moment are
served one after the other and never get the same number. Because the call runs
inside the sign-up transaction, a failed sign-up rolls the number back and the
sequence has no gaps. A test signs up eight patients at once and checks they get
1 to 8. The same counters will issue token numbers in Stage 5.

## 10.4 The patient record

`Patient` is separate from the login (`ApplicationUser`):

- **Family members.** One account can look after up to 10 records: the holder
  and, for example, children or an elderly parent (`POST /me/patients`). A
  family member uses the holder's phone number unless another is given.
- **Walk-ins.** The front desk (Stage 4) can register a patient who has no
  account; `LinkToAccount` attaches such a record to an account later, and
  refuses to move a record that already belongs to another account.
- **Allergies** are coded (`AllergenCatalog`, `GET /allergens`), each with a
  severity. Anything not in the list is `other` with a description. "No known
  allergies" is a separate, explicit tick, because a doctor must be able to tell
  "checked, none" from "never asked". Both at once is refused.
- **Emergency contact** (name, relationship, phone) is optional but must be
  complete when given.
- **National identity number (CNIC)** is optional. It is checked
  (`42101-1234567-1` or 13 digits), encrypted with ASP.NET Core Data Protection
  (`NationalIdProtector`, purpose `Hms.Patients.NationalId.v1`) and stored only
  encrypted, with its last four digits kept separately so screens can show
  `*****-****567-1` without decrypting. In the update request, `null` leaves it
  as it is and `""` removes it.
- **Reminder preference**: used by appointment and follow-up reminders (Stage 7).

Allergies and the emergency contact are JSON (`jsonb`) columns: they are small,
always read with the patient and never searched on their own.

A patient asking for someone else's record id gets `404`, never `403`, so ids
reveal nothing.

## 10.5 Staff accounts

`StaffService` (management only, `/staff`):

| Rule | Why | Error |
| --- | --- | --- |
| Roles are Management, Manager or Doctor only | Patients sign up themselves; nobody can create a platform owner | `400` on `role` |
| Accounts start with a temporary password and `mustChangePassword` | Management never knows anyone's real password | |
| Active staff accounts may not exceed the plan's `maxStaff` | The plan the hospital pays for | `422 staff_limit_reached` |
| You cannot disable yourself or change your own role | Prevents locking yourself out by accident | `422 cannot_disable_self`, `cannot_change_own_role` |
| A hospital always keeps one active management account | Otherwise nobody could manage it | `422 last_management_account` |
| Disabling, changing a role or resetting a password ends all the person's sessions | The old role or password must stop working at once | |
| Re-enabling counts against the plan limit again | A disabled account frees its place | `422 staff_limit_reached` |

Temporary passwords look like `tiger-4821-river` (`TemporaryPasswordGenerator`):
easy to read out at a desk, about 40 bits of randomness, and useless after the
first login because the person must change it. They are returned once in the
response and never stored readable.

The platform owner gives a new hospital its first management account through
`POST /api/v1/platform/hospitals/{id}/management-accounts`. For that one call
the request switches into the hospital's scope, so both isolation locks still
apply; the platform owner cannot read anything else in the hospital.

## 10.6 Forgotten passwords

Patients reset their own password with a six-digit code
(`PasswordResetService`):

| Protection | Detail |
| --- | --- |
| Same answer for every number | `forgot-password` always answers `202`, so it cannot be used to find out who has an account |
| Only a hash is stored | SHA-256 of user id and code; compared in constant time |
| Short life | 15 minutes |
| Few guesses | 5 wrong tries burn the code |
| No flooding | At most 3 codes per account per hour; extra requests are silently ignored |
| Newest code only | Older codes stop working when a new one is issued |
| Password checked first | A weak new password is refused before the code is used, so the person can try again with the same code |
| Clean slate | A reset clears a lockout and ends every session |

From Stage 7 the code goes by text to the account's phone through the message
outbox, and is wiped from the outbox once sent
([chapter 15.6](15-reminders-and-messages.md#156-sensitive-messages),
[ADR-0043](../decisions/0043-sensitive-messages-are-wiped.md)). Until the
hospital chooses an SMS provider, texts are written to the server log (with the
body only in Development). Staff who forget
their password ask management to reset it.

## 10.7 Roles and policies

| Policy | Roles | Used for |
| --- | --- | --- |
| `signed-in` | Anyone signed in, even with a temporary password | Who am I, log out, change password |
| `platform-owner` | Platform owner | `/api/v1/platform/hospitals/*` |
| `hospital-user` | Management, manager, doctor, patient | Later stages |
| `staff` | Management, manager, doctor | Later stages |
| `management` | Management | Staff accounts, audit log |
| `desk` | Manager, management | The front desk (Stage 4+) |
| `doctor` | Doctor | Clinical screens (Stage 5+) |
| `patient` | Patient | `/me/patients` |

Every policy except `signed-in` also requires that the person has replaced a
temporary password (`403 password_change_required`). The tenant middleware has
already refused sessions from another hospital (`403 wrong_hospital`). The test
`RoleAccessTests` calls every protected area as every role.

## 10.8 The audit log

The plan requires a record of who viewed or changed patient data. HMS writes
the audit log in two ways ([ADR-0024](../decisions/0024-audit-log.md)):

1. **Automatically on save.** `AuditSaveChangesInterceptor` runs inside every
   `SaveChanges`. For each record marked `IAuditable` (patients now, visits and
   prescriptions later) and for the account fields people care about (name,
   phone, email, role, active), it adds an entry with the fields that changed,
   before and after, in the same transaction as the change. Role changes and
   enabling or disabling an account get their own actions (`RoleChanged`,
   `AccountDisabled`, `AccountEnabled`).
2. **Explicitly** through `IAuditLog` for events that change nothing: viewing a
   patient record, logging in, a failed login, logging out, changing or
   resetting a password.

Each entry stores the hospital, time, user id, the user's name and role at the
time, action, record type and id, details (JSON), IP address and the request's
trace id (so an entry can be matched with server logs).

What never reaches the log: password hashes, security stamps, lockout counters,
temporary passwords and reset codes. Encrypted columns appear only as
`{"changed": true}`, and from Stage 6 so do a patient's allergies, "no known
allergies" and blood group, and every field of a clinical record such as a visit
([chapter 14.6](14-visit-record.md#146-the-audit-log-and-clinical-content)),
because management reads this log.

The table is **append-only**. A trigger refuses `UPDATE`, `DELETE` and
`TRUNCATE` for every database role including the table owner, and the app role
also loses those rights. A test tries all three as the owner and checks they
fail. Like every hospital table, the log has row-level security, and platform
actions (no hospital) are visible only in the platform scope.

Management searches it with `GET /audit` (filters: from, to, user, record type,
record id, action; newest first, 50 a page on screen).

## 10.9 Screens

| Path | Who | What |
| --- | --- | --- |
| `/{hospital}/login` | Everyone | Phone and password; links to sign-up and password reset |
| `/{hospital}/register` | New patients | Sign-up, then signed in |
| `/{hospital}/forgot-password`, `/reset-password` | Patients | Request a code, then choose a new password |
| `/{hospital}/home` | Every role | The role's starting page (filled in by later stages) |
| `/{hospital}/account/password` | Every role | Change password; forced first for temporary passwords |
| `/{hospital}/records`, `/records/new`, `/records/{id}` | Patients | Own and family records, allergies, emergency contact, CNIC |
| `/{hospital}/staff`, `/staff/new`, `/staff/{id}` | Management | Staff list with filters, create (temporary password shown once), edit, disable, enable, reset |
| `/{hospital}/audit` | Management | Audit log with filters |
| `/platform/hospitals/{id}` | Platform owner | New section: management accounts |

Each hospital's session cookie is stored only for that hospital's path
(`hms_s_{hospital}`), so a session from one hospital never opens another; a
browser test checks this.
