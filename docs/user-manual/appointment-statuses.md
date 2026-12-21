# Appointment statuses explained

**Booked and Cancelled are used from Stage 4; the rest arrive in Stage 5.** Every appointment moves through a fixed set of
statuses. HMS refuses any change that skips a step, which keeps the queue,
reports and audit log accurate.

| Status | Meaning | Who moves it here |
| --- | --- | --- |
| Booked | A patient has a time with a doctor | Patient (online) or manager (phone or desk) |
| Checked in | The patient has arrived and has a token number | Manager at the desk (walk-ins start here) |
| In consultation | The doctor is seeing the patient | Doctor |
| Completed | The visit is finished and recorded | Doctor |
| Cancelled | The appointment was cancelled; the time is free again at once | Patient (before the cut-off), or manager or management at the desk with a reason |
| No-show | The patient did not arrive | Manager, after the slot ends |

The normal path:

```
Booked → Checked in → In consultation → Completed
```

An appointment can leave that path only by being cancelled (from Booked) or
marked as a no-show (from Booked, after the slot ends). Walk-ins skip booking
and start at Checked in.
