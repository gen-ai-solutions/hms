# Management guide

You lead your hospital on HMS: you set it up, create staff accounts, and see
hospital-wide reports and the audit log. You do not see clinical notes.

## Available now (Stage 2)

## Your first login

The platform owner (or another management user) creates your account and gives you a **temporary password** in
person (it looks like `tiger-4821-river`).

1. Open your hospital's address and choose **Log in**.
2. Enter your mobile number and the temporary password.
3. HMS asks you to choose your own password. Enter the temporary password as
   the current one, then your new password (at least 8 characters; a short
   sentence works well), and choose **Change password**.
4. You land on your home page.

If you forget your password, ask another management user or the platform owner to reset it; you get a new
temporary password and are logged out everywhere. After 5 wrong passwords the
account is locked for 15 minutes. You are logged out after 30 minutes without
activity.

### Adding a staff account

1. Choose **Staff**, then **Add staff account**.
2. Enter the person's name and **mobile number** (this is their login), choose
   the role and, if you like, an email.
   - **Doctor:** sees their own patients and visits.
   - **Manager:** runs the front desk and schedules. Cannot see clinical notes.
   - **Management:** what you can do. Cannot see clinical notes either.
3. Choose **Create account**. HMS shows a **temporary password once**. Give it
   to the person in person or by phone; it cannot be shown again. They must
   change it at their first login.

Your plan limits how many active staff accounts you can have. When you reach
it, disable an account you no longer need or ask the platform owner for a
higher limit.

### Finding and changing an account

The staff list can be searched by name or the last digits of a phone number and
filtered by role and status. Open a name to:

- **Edit** the name, role or email. Changing the role logs the person out so the
  new role takes effect when they log in again.
- **Disable account** when someone leaves or is on long leave. They are logged
  out at once and cannot log in. **Enable account** brings it back (it counts
  against your plan limit again).
- **Reset password** when someone forgets theirs. You get a new temporary
  password, shown once, and they are logged out everywhere.

To protect the hospital, you cannot disable yourself or change your own role,
and the hospital always keeps at least one active management account.

### The audit log

Choose **Audit log** to see who did what: logins and failed logins, accounts
created or changed, passwords changed or reset, and every view or change of a
patient record, with the time, the person and their role, what changed (before
and after) and where from. Filter by date and by action; select a record type
to see everything about that record. Entries can never be edited or deleted.
National identity numbers are never shown, only that they changed.

### Patients who forget their password

Patients reset their own password with a code sent to their phone by text. A
patient who cannot receive it gets a temporary password from the front desk in
person (see the [manager guide](manager.md#online-access-and-passwords)).

## Setting up your hospital (Stage 3)

Do these in order the first time: hospital setup, departments, managers,
doctors, schedules.

### Hospital setup

Choose **Hospital setup**.

- **Opening hours:** choose **Add a period** for each open period (day, from,
  to). A day can have several periods, for example 08:00 to 14:00 and 17:00 to
  21:00. A day with no period is closed. Leave the list empty if you do not want
  a hospital-wide limit. Doctors' sessions must fall inside these hours unless
  their department sets its own.
- **Booking rules:** how long before an appointment patients can still cancel or
  move it (default 120 minutes), how many days ahead they can book (default 30),
  and how soon before a slot they can still book (default 60 minutes; the front
  desk can always book later).
- **Holidays:** add each day the outpatient service is closed (Eid, national
  holidays). No appointments are offered on those days.

You cannot shrink the hours while a doctor's session would fall outside them:
change that doctor's schedule first.

### Departments

Choose **Departments**, then **Add department**: a name, an optional
description, and the department's own hours if they differ from the hospital's.
Open a department to change it, to tick the **managers** who run it, or to
**close** it (only when none of its doctors still take bookings). Closed
departments disappear from patients' screens and can be reopened.

### Doctors

Choose **Doctors**, then **Add doctor**.

1. Choose **Create a new doctor account** (name and mobile number) or **Use an
   existing doctor account** made earlier under Staff.
2. Choose the department and enter the specialty, qualifications, **PMDC
   registration number** (unique in your hospital), consultation fee in rupees,
   and appointment length (default 15 minutes).
3. Choose **Add doctor**. For a new account, HMS shows a temporary password once.

Open a doctor to change the profile, untick **Patients can book this doctor** to
hide them from booking for a while, set their **weekly schedule** (the sessions
they see patients, inside the opening hours), and enter or decide **time off**.
Your plan limits how many doctors you can have.

### Time off

**Time off** lists requests waiting for a decision (approve, or decline with a
note) and time off already agreed (which you can cancel). Time off you enter for
a doctor is approved at once.

## The front desk (Stage 4)

You can use the front desk exactly as managers do: the day list, needs
attention, finding and registering patients, booking, moving and cancelling,
online access and password resets, and on the day check-in, walk-ins, fees,
no-shows and the queues (Stage 5), and follow-ups due (Stage 6). Visit records
and clinical notes are for doctors only: you cannot open them, and the audit log
shows that a record was viewed or changed, by whom and when, but never what it
says. A patient's allergies and blood group appear there only as "changed". See the
[manager guide](manager.md#the-front-desk-stage-4). Under **Hospital setup** you
set the rules patients book by: the cut-off for changes, how far ahead they can
book and the minimum notice. Your plan's monthly appointment limit counts every
booking, online and at the desk.

## Messages to patients (Stage 7)

HMS sends patients a confirmation when they are booked, a notice if the
appointment is moved or cancelled, reminders 24 hours and 2 hours before, a note
when their visit summary is ready, and a reminder to book a follow-up. Messages
go by email when the patient has an address, otherwise by text. They never
include medical details.

- **Turn reminders off** for the whole hospital in **Hospital setup** (untick
  **Send appointment reminders**). Confirmations and cancellations still go.
- **Messages** lists everything sent or waiting, newest first. Filter by status:
  Waiting, Sent, Failed (with the error and number of tries), No longer needed
  (the appointment changed) and Skipped (for example a follow-up already booked).
  **Send again** retries a failed message. Password reset codes are never shown.

Text messages need an SMS provider account in the hospital's name. Until one is
connected, texts are written to the server log and shown as sent here; patients
with an email address get their messages by email.

## Reports (Stage 8)

You see the whole hospital, and can narrow a report to one department.

Open **Reports** from the top bar or your home page.

**Today** (top of the page) shows, for each doctor: how many are booked and
still to arrive, how many are waiting now, how many have been seen, and
no-shows; the average wait so far and the **longest wait** right now, in amber
from an hour. Under it, **Next 7 days** shows how many appointments are booked
for each coming day, so you can see a busy day coming and add a session or ask
a doctor to stay on.

**A period** (below): choose **From**, **To** and, if you like, a
**Department**, then **Show**. With no dates you see the last 30 days. You can
choose up to 366 days. You see:

- **Appointments**, split into online, at the desk and walk-ins.
- **Seen**, and the **no-show rate**: of the appointments that were due, how
  many patients did not come. It turns amber at 15%. Appointments still to come
  do not count against it.
- **Patients**: different patients seen in the period, and how many are new.
- **Average wait**: from check-in to the doctor starting.
- **Fees collected**, by payment method, counted on the day the money was taken,
  so it matches the cash drawer; fees waived; and visits seen but not yet paid.
- Tables **by doctor** (with the time patients spend with the doctor), **by
  department** and **by day**.

**Download CSV** saves the same period as a spreadsheet file, one row per doctor
per day. Each download is recorded in the audit log.

Reports never show diagnoses, prescriptions or clinical notes: they are built
from appointments only. A dash means there is nothing to measure yet (for
example no one has been seen), which is different from zero.

## Two-step login and security (Stage 9)

- Turn on two-step login for your own account (see [Getting started](getting-started.md#two-step-login-everyone)).
  It is strongly recommended for every management account.
- **Staff** shows a **Two-step** badge for everyone who uses it.
- Someone who lost their phone and their recovery codes: open them under **Staff**
  and choose **Turn off two-step**. They are logged out everywhere, can log in with
  their password, and should set it up again on their new phone. Check it is really
  them (in person or by a call to the number you know) before you do this. You
  cannot turn it off this way for your own account; use your own recovery codes, or
  ask another management account.
- The **audit log** records when two-step login is turned on, turned off (by whom)
  and when recovery codes are renewed, and each login says whether a recovery code
  was used.
