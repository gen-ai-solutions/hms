# 14. The visit record

Stage 6 adds what happens inside the consultation room: the doctor records
vitals, the complaint, clinical notes, diagnoses, a prescription, advice and a
follow-up, and signs it. Patients read a summary; the desk sees follow-ups
without clinical content; management never sees clinical content at all.

## 14.1 The pieces

| Piece | Where | What it does |
| --- | --- | --- |
| `Visit`, `VisitStatus` | `Domain/Visits/Visit.cs` | One visit per appointment: draft, then signed (`Final`); addenda after signing |
| `Vitals`, `Diagnosis`, `PrescriptionLine`, `Addendum` | same file | Values with their own checks (human ranges, ICD-10 format, required fields) |
| `MedicineAllergyCheck` | `Domain/Visits/MedicineAllergyCheck.cs` | Matches prescribed medicines to recorded medicine allergies by drug class |
| `IClinicalRecord` | `Domain/Common/IAuditable.cs` | Marks records whose values never enter the audit log |
| `DoctorVisitService` | `Application/Visits` | Workspace, save, sign, addenda, history, still to sign |
| `PatientVisitService`, `FollowUpService` | `Application/Visits` | Patients' summaries; the desk's follow-ups |
| `VisitConfiguration`, migration `AddVisits` | Infrastructure | `visits` table with JSON parts, forced row-level security |
| `HospitalVisitEndpoints` | Api | All Stage 6 endpoints ([API 3.13](03-api-reference.md#313-the-visit-record-stage-6)) |

## 14.2 Writing and signing

1. The doctor calls the patient (Stage 5). From then on, while the appointment is
   `InConsultation` or `Completed`, the visit can be written (`422 visit_not_open`
   before). Notes are often finished after the patient leaves, so finishing the
   consultation does not close the record.
2. `PUT /me/doctor/appointments/{id}/visit` saves the whole draft each time; the
   first save creates it. Only the appointment's own doctor can (`404` for anyone
   else).
3. `POST …/visit/sign` makes it final. It needs a complaint or at least one
   diagnosis (`422 visit_incomplete`), so an empty visit is never signed.
4. A signed visit is never edited (`422 visit_signed`). Corrections and later
   results go in **addenda** (`POST …/visit/addenda`), each with the time and the
   doctor's name. This keeps what the patient was told at the time, which matters
   medically and legally ([ADR-0037](../decisions/0037-signed-visits-change-only-by-addendum.md)).

`GET /me/doctor/unsigned` lists the doctor's seen patients from the last 30 days
whose visit is a draft or not written, and "My day" shows it as "Still to sign".

## 14.3 What is checked

| Part | Rule |
| --- | --- |
| Vitals | All optional. Temperature 30–45 °C, pulse 20–250, blood pressure 50–300 over 20–200 (both or neither, upper above lower), breathing 4–80, oxygen 50–100 %, weight 0.3–400 kg, height 20–250 cm. Values outside are refused as typing mistakes (`vitals.temperatureC` and so on). BMI is worked out from weight and height |
| Diagnoses | Up to 10; words required, ICD-10 code optional and checked for shape (`J06.9`, `E11`; stored in capitals) |
| Prescription | Up to 20 lines; medicine with strength, dose and frequency required; duration 1–365 days or empty for ongoing |
| Follow-up | A date after the visit and within a year; a note needs a date |
| Text | Complaint 500, notes 10,000, advice 2,000, follow-up note 300 characters |

## 14.4 Medicine allergies

Allergies are coded by drug class (Stage 2), so the check can be reliable for
what it covers. When a prescribed medicine's name matches a recorded medicine
allergy (for example "Augmentin" or "Amoxicillin" for penicillins, "Brufen" for
NSAIDs), saving is refused with `400 allergy_warning` and a field error on
`prescription[i].allergyOverrideReason` naming the allergy. The doctor either
changes the medicine or gives a reason to prescribe anyway, which is kept on
that line and shown with it. The list covers common generic and Pakistani brand
names per class; it is a safety net, not a drug database, and the doctor stays
responsible ([ADR-0039](../decisions/0039-medicine-allergy-check-by-class.md)).

## 14.5 Who sees what

| Who | Sees | How |
| --- | --- | --- |
| The appointment's doctor | Everything, including clinical notes | Workspace and history; every look is logged |
| Another doctor | The patient's signed history (all doctors) only if the patient has, or had, an appointment with them | `GET /me/doctor/patients/{id}/history`; otherwise `404`, so doctors cannot look people up. Their own drafts too; never other doctors' drafts |
| The patient (and the account holder for family) | Signed visits: vitals, complaint, diagnoses, prescription, advice, follow-up, addenda. **Not** the clinical notes | `GET /me/visits`; drafts are "not found" |
| Desk (managers, management) | Follow-ups due: patient, doctor, date, booked or not. No reason, note or diagnosis | `GET /desk/follow-ups` |
| Management | Nothing clinical, not even in the audit log | No route; see 14.6 |

Keeping the clinical notes from patients follows the plan's split between the
doctor's working notes and the summary given to the patient
([ADR-0038](../decisions/0038-patient-summary-without-clinical-notes.md)).

## 14.6 The audit log and clinical content

Management reads the audit log, so the log must not leak what management may
not see. `Visit` implements `IClinicalRecord`: its audit entries keep who, when
and **which fields** changed, with each value shown only as `{"changed": true}`.
A patient's allergies, "no known allergies" and blood group are masked the same
way on patient records (they were logged in full in Stage 2; this stage fixes
that). Views of a visit (`Visit`) and of a history (`PatientHistory`) are
logged as `View` entries with ids only. A test reads the whole audit log as
management and checks that no note, diagnosis, medicine or allergy appears.

## 14.7 Follow-ups

A signed visit with a follow-up date appears on the desk's list from 30 days
before to 14 days after today (`from`, `to` change the range, up to a year). It
counts as **booked** when the patient has a later, active appointment with the
same doctor; nothing is stored, so moving or cancelling that appointment changes
the list at once. The patient also gets a message three days before the due date, skipped if it is already booked ([chapter 15](15-reminders-and-messages.md)).

## 14.8 Data

`visits`: `id`, `hospital_id`, `appointment_id` (unique), `patient_id`,
`doctor_id`, `status`, `vitals` (jsonb), `chief_complaint`, `clinical_notes`,
`diagnoses` (jsonb list), `prescription` (jsonb list), `advice_to_patient`,
`follow_up_date`, `follow_up_note`, `addenda` (jsonb list), `created_at`,
`updated_at`, `signed_at`, `signed_by`, `xmin`. Indexes on `(patient_id,
created_at)` and `(hospital_id, follow_up_date)` where a date is set. A
visit's parts are always read and written with it, so they are JSON columns
rather than separate tables ([ADR-0040](../decisions/0040-visit-parts-as-json.md)).

## 14.9 Screens

| Path | Who | What |
| --- | --- | --- |
| `/{hospital}/clinic` | Doctor | "Visit record" next to the patient being seen; seen patients link to their visit; "Still to sign" |
| `/{hospital}/clinic/visits/{appointmentId}` | Doctor | Patient banner with allergies first; the visit form (`VisitEditor`) with Save draft and Sign visit; once signed, the record and an addendum form |
| `/{hospital}/clinic/patients/{patientId}` | Doctor | The patient's history |
| `/{hospital}/visits` and `/visits/{id}` | Patient | Visit summaries for them and their family, printable, with a link to book the follow-up |
| `/{hospital}/desk/follow-ups` | Desk | Follow-ups due, booked or not, with "Book follow-up" |

`VisitEditor` keeps the whole draft in the browser and sends it as JSON in one
hidden field; `lib/visit-form.ts` turns it into the API request (blank rows
dropped, numbers read with a comma or a dot) and is unit tested. Field errors
come back keyed like `prescription[1].dose` and show under the right box.
