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

Patients reset their own password with a code sent to their phone. Until email
and text messages are set up (Stage 7), only the development copy can deliver
these codes; until then the front desk resets a patient's password in person
(Stage 4).

## Coming in Stage 3: hospital setup

- Add and edit departments and their opening hours.
- Add doctors: department, specialty, registration number, fee and slot length.
- Assign managers to the departments they run.
- Set hospital settings: opening hours and how close to an appointment patients
  may still cancel (default 2 hours).

## Coming in Stage 8: reports

- Bookings by department and over time.
- No-shows.
- Doctor workload.
- Fees collected at the desk.

## Coming in Stage 9: security

- Two-step login for your account.
