# Appointment statuses explained

Every appointment moves through a fixed set of
statuses. HMS refuses any change that skips a step, which keeps the queue,
reports and audit log accurate.

| Status | Meaning | Who moves it here |
| --- | --- | --- |
| Booked | A patient has a time with a doctor | Patient (online) or manager (phone or desk) |
| Checked in | The patient has arrived and has a token number | Manager at the desk (walk-ins start here) |
| In consultation | The doctor is seeing the patient | Doctor |
| Completed | The visit is finished and recorded | Doctor |
| Cancelled | The appointment was cancelled; the time is free again at once | Patient (before the cut-off), or manager or management at the desk with a reason |
| No-show | The patient did not arrive | Manager or management, after the appointment time has ended |

The normal path:

```
Booked → Checked in → In consultation → Completed
```

An appointment can leave that path only by being cancelled (from Booked, or
from Checked in when the patient leaves before being seen) or marked as a
no-show (from Booked, after the time has ended). A check-in made by mistake can
be undone (back to Booked) until the doctor calls the patient. Walk-ins skip
booking and start at Checked in.
