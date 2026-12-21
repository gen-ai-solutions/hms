# HMS user manual

How to use HMS, written for the people who use it every day. Each role has its
own guide. Sections marked **Coming in Stage N** describe what that role will be
able to do; they are filled in with step-by-step instructions as each feature
is built.

**Covers up to:** Stage 7 (reminders and messages). The platform owner manages
hospitals and gives each one a management account; management adds staff and
reads the audit log; patients sign up, reset their password and keep their own
and their family's records. Management sets up hours, holidays, departments and
doctors; managers run schedules and time off; doctors request time off.
Patients book, move and cancel online; the front desk books for anyone, registers
walk-ins and gives them online access. On the day the desk checks patients in
with a token, takes fees and adds walk-ins; doctors call patients in arrival
order; a waiting-room screen shows the token being seen. Doctors write and sign visit
records with an allergy check; patients read and print their summaries; the
desk sees follow-ups due. Patients get confirmations, reminders and notices by
email or text; management sees every message.

## Who does what

| Role | Who it is | Guide |
| --- | --- | --- |
| Platform owner | Runs the HMS platform and its customer hospitals | [platform-owner.md](platform-owner.md) |
| Management | A hospital's leadership and admin | [management.md](management.md) |
| Manager / supervisor | Front desk lead or department head | [manager.md](manager.md) |
| Doctor | Consultants and medical officers | [doctor.md](doctor.md) |
| Patient | Anyone booking care at a hospital | [patient.md](patient.md) |

Each role sees only what its job needs, and only inside its own hospital. The
platform owner manages hospitals but never sees patient records. Management sees
reports and the audit log but not clinical notes.

## What is available when

| Feature | Stage | Roles |
| --- | --- | --- |
| Home screen and system status | 0 (available) | Everyone |
| Hospitals on the platform, hospital public page | 1 (available) | Platform owner; everyone |
| Sign up, log in, log out, reset password | 2 (available) | Everyone |
| Staff accounts and roles, audit log | 2 (available) | Management |
| Patient records, family members, allergies | 2 (available) | Patient |
| Departments, doctors, schedules, fees, time off | 3 (available) | Management, manager, doctor |
| Booking, cancelling, rescheduling | 4 (available) | Patient, manager, management |
| Check-in, token numbers, queue, walk-ins, no-shows | 5 (available) | Manager, management, doctor, patient |
| Visit record and prescriptions | 6 (available) | Doctor, patient; desk sees follow-ups |
| Confirmations, reminders and notices by email or text; the outbox | 7 (available) | Patient, management |
| Reports: today, any period, CSV download; platform usage dashboard | 8 (available) | Manager, management, platform owner |
| Two-step login for everyone; management can turn it off for a lost phone | 9 (available) | Everyone; management |

## Contents

1. [Getting started](getting-started.md): opening HMS, browsers and phones, language, getting help
2. [Platform owner guide](platform-owner.md)
3. [Management guide](management.md)
4. [Manager / supervisor guide](manager.md)
5. [Doctor guide](doctor.md)
6. [Patient guide](patient.md)
7. [Appointment statuses explained](appointment-statuses.md)

## Words used in this manual

| Word | Meaning |
| --- | --- |
| Appointment | A booked time with a doctor |
| Slot | A free time a doctor can see a patient (15 minutes unless the hospital sets otherwise) |
| Walk-in | A patient who arrives without booking |
| Token number | The number a patient gets at check-in; patients are seen in arrival order |
| No-show | A booked patient who did not arrive |
| Follow-up | A later visit the doctor asks for |
