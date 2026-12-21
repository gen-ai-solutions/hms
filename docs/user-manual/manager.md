# Manager / supervisor guide

You run one or more departments day to day: doctor schedules, the front desk,
and the live queue. You do not see clinical notes.

## Available now (Stage 2)

## Your first login

Management creates your account and gives you a **temporary password** in
person (it looks like `tiger-4821-river`).

1. Open your hospital's address and choose **Log in**.
2. Enter your mobile number and the temporary password.
3. HMS asks you to choose your own password. Enter the temporary password as
   the current one, then your new password (at least 8 characters; a short
   sentence works well), and choose **Change password**.
4. You land on your home page.

If you forget your password, ask management to reset it; you get a new
temporary password and are logged out everywhere. After 5 wrong passwords the
account is locked for 15 minutes. You are logged out after 30 minutes without
activity.

Your home page links to the front desk and patients.

## Schedules and time off (Stage 3)

Management assigns you to the departments you run. You then see those
departments' doctors under **Doctors**, and only theirs.

- **Weekly schedule:** open a doctor, choose **Add a period** for each clinic
  session (day, from, to) and **Save schedule**. A doctor can have a morning and
  an evening session on the same day. Sessions must fit inside the department's
  opening hours (or the hospital's), must not overlap, and must be long enough
  for at least one appointment.
- **Time off:** **Time off** shows requests from your doctors. **Approve** them,
  or **Decline** with a note. You can also enter time off for a doctor yourself
  (it is approved at once) and cancel agreed time off that has not ended. Leave
  the times empty for whole days.

Approved time off removes those slots at once. Bookings already made in that
time are listed on the front desk under **Needs your attention** for you to move. Doctors' fees and profiles are set by
management.

## The front desk (Stage 4)

The front desk covers the whole hospital, not only your departments, so one
counter can serve everyone.

### The day list

Choose **Front desk**. You see the day's appointments in time order. Pick a
**Date** or a **Doctor** and choose **Show**. Each row can be
cancelled with a **Reason** (for example "patient called" or "doctor on leave").

**Needs your attention** lists booked appointments that now clash with approved
time off or a holiday added later, or whose doctor stopped taking bookings.
Nothing is moved automatically: call the patient, then move or cancel.

### Finding or registering a patient

Choose **Patients** and search by name, phone number (any usual way) or record
number, at least 3 characters. Open a patient to see their details and
appointments. Opening a record is logged.

If they are new, fill in **Register a new patient** (name, phone, date of birth,
sex; email optional) and choose **Register patient**. HMS refuses a second
record with the same name, phone and date of birth, so search first.

### Booking, moving and cancelling for a patient

On the patient's page, pick the **Doctor** and choose **Choose a time**, pick a
time and choose **Book appointment**. At the desk you can book from now (no
minimum notice) and up to 90 days ahead, and you can move or cancel at any time
before the visit; cancelling needs a reason. The same per-day rule and the
no-double-booking rule apply.

### Online access and passwords

- **Give online access:** for a patient the desk registered who now wants to use
  the website. Check who they are, then give them the temporary password shown
  once. They log in with their phone number and must choose a new password. Their
  record number and appointments stay the same.
- **Reset online password:** for a patient who has forgotten theirs and cannot
  receive a code. They are logged out everywhere and must choose a new one.

## The clinic day (Stage 5)

### Checking patients in

On **Front desk**, today's booked patients have **Check in**. If they pay now,
pick the method under **Fee now** (cash, card, bank transfer or mobile wallet)
first; otherwise leave it at **Not yet**. The patient gets the next **token**
for that doctor today and joins the queue. Patients are seen in the order they
arrive, whatever time they booked.

Checked in the wrong patient? Choose **Undo check-in** before the doctor calls
them. The token is not given out again; they get a new one when checked in.

A patient who leaves before being seen: choose **Left** and give a reason.

### Walk-ins

Find or register the patient under **Patients**, open their record, and use
**Add to today's queue**: pick the doctor, add a reason if you like, and choose
**Add walk-in**. HMS shows their token. A walk-in does not take anyone's booked
time. It is refused if the doctor has no clinic today, is on time off, or the
hospital is closed, and if the patient already has an appointment with that
doctor today (check that one in instead).

### Fees

Unpaid fees show **Take payment** (choose the **Method**) and **Waive fee**
(give the reason, for example "hospital staff"). A fee can be settled once.
Each payment gets a receipt number such as `RCT-000042`, shown on the day list.

### Patients who did not come

Once a booked patient's time has ended, **Did not come** marks them as a
no-show. At the end of the day, **Mark the rest as not coming** does this for
every booked patient whose time has passed; patients already checked in are
left alone.

### Today's queues and the waiting-room screen

**Queues** shows each doctor: who is with them, who is waiting in token order
and for how long, who has not arrived, and the average wait. It refreshes every
30 seconds.

**Open the waiting-room screen** opens a page for a television in the waiting
area. It needs no login and shows only token numbers, never names. Leave it open
and it refreshes every 15 seconds. To show one department, add
`?departmentId=` and the department's id to the address.

## Follow-ups (Stage 6)

**Follow-ups** on the front desk lists patients a doctor asked to come back, by
due date, and whether they have already booked with that doctor. **Book
follow-up** opens booking for that patient and doctor. You see only who and
when, never the medical reason. You cannot open visit records or clinical notes.

## Reports (Stage 8)

You see the departments you manage, and only those. If management has not
assigned you a department yet, your reports are empty.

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

## Two-step login (Stage 9)

You can turn on two-step login for your account, and it is recommended. See
[Getting started](getting-started.md#two-step-login-everyone). If you lose your
phone and your recovery codes, ask management to turn it off for you.

When you give a patient a new password at the desk (**Reset password** on their
record), their two-step login is turned off too, so check it is really them.

See also: [Appointment statuses explained](appointment-statuses.md).
