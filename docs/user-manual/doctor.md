# Doctor guide

You see your own day and week, work through your queue, and record each visit.
You can open the history only of patients booked with you.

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

Your home page will show your clinic day and queue from Stage 5.

## Your schedule and time off (Stage 3)

Choose **My schedule** to see your department, specialty, fee, appointment length
and weekly sessions. Your manager or management sets the sessions; ask them for
changes.

To ask for time off, enter the first and last day (and times, if it is only part
of a day), an optional reason, and choose **Request time off**. It shows as
**Waiting** until your manager approves or declines it. You can cancel a request,
or approved time off that has not ended. Two periods of time off cannot overlap.

If **My schedule** says your profile has not been set up, ask management.

## Your clinic day (Stage 5)

Choose **My day**. The page refreshes on its own every 20 seconds.

- **Waiting** lists the patients who have arrived, in the order they arrived,
  with their token number, record number and how long they have waited.
- Choose **Call next patient** to call the lowest token. They appear under
  **Now seeing**.
- When you are done, choose **Finish consultation**. You can only see one
  patient at a time, so finish before calling the next.
- To see someone out of turn (an emergency, an elderly patient), choose
  **Call now** beside their name. Everyone else keeps their place.
- **Not arrived yet** shows booked patients who have not checked in, and
  **Seen today** the ones you have finished, with the average wait.

Patients are checked in at the front desk, not by you.

## The visit record (Stage 6)

### Writing the visit

After **Call next patient**, choose **Visit record**. The top of the page shows
the patient's age, sex, blood group and **allergies** in red. If it says "No
allergies recorded", ask the patient.

Fill in what you need; everything is optional until you sign:

- **Vitals:** temperature, pulse, blood pressure (both numbers), breathing rate,
  oxygen saturation, weight and height. BMI is worked out for you. Numbers far
  outside human ranges are refused as typing mistakes.
- **Complaint:** why the patient came.
- **Clinical notes (doctors only):** history, examination and your reasoning.
  Patients, managers and management never see this.
- **Diagnoses:** in words, with an ICD-10 code if you like (for example J06.9).
  **Add a diagnosis** for more.
- **Prescription:** **Add a medicine** for each one: medicine and strength, dose,
  how often, number of days (empty for ongoing) and instructions.
- **Advice for the patient:** this is what the patient reads, so write it for them.
- **Follow-up on:** a date, and a short note for the patient.

**Save draft** keeps your work; you can come back to it from **My day**. You can
finish the consultation and write the notes afterwards.

### Allergy warning

If a medicine matches one of the patient's recorded medicine allergies by drug
class (for example amoxicillin or Augmentin for a penicillin allergy), HMS
refuses to save and names the allergy under that medicine. Change the medicine,
or give a **reason to prescribe despite the allergy**; the reason is kept with
the prescription. This check knows common names, not every brand: you remain
responsible for the prescription.

### Signing and addenda

**Sign visit** makes the record final; it needs at least a complaint or a
diagnosis. After that the patient can read the summary. A signed visit cannot be
changed: use **Add an addendum** for corrections or later results; it is shown
with the date and your name.

**Still to sign** on **My day** lists patients from the last 30 days whose visit
is a draft or not written.

### A patient's history

**History** on the visit page shows the patient's signed visits with every doctor
at this hospital, newest first. You can open a patient's history only if they are
or were booked with you. Every time you open a record or a history, it is logged.

## Later: AI help

- A medication safety check against the patient's allergies and past
  prescriptions (after Stage 6).
- Dictation into the visit record (after Stage 6).

See also: [Appointment statuses explained](appointment-statuses.md).
