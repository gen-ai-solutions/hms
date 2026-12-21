# 15. Reminders and messages

Stage 7 sends patients the messages a hospital is expected to send: a
confirmation when an appointment is booked, notices when it is moved or
cancelled, reminders 24 hours and 2 hours before, a note when a visit summary is
ready, a reminder to book a follow-up, and password reset codes. Every message
goes through an **outbox** in the database and is sent by a background
**dispatcher**.

## 15.1 The pieces

| Piece | Where | What it does |
| --- | --- | --- |
| `Notification` and its enums | `Domain/Notifications/Notification.cs` | One message to one person: kind, channel, recipient, subject, body, when to send, status, tries, last error |
| `MessageTemplates` | `Application/Notifications` | The words of every message, in one place |
| `PatientMessages` | `Application/Notifications` | Queues the right messages when an appointment or visit changes |
| `OutboxService` | `Application/Notifications` | Management's list and "send again" |
| `NotificationDispatcher`, `NotificationDispatcherHostedService` | `Infrastructure/Notifications` | Picks due messages, checks they are still wanted, sends, records the result |
| `IMessageSender`: `SmtpEmailSender`, `LogMessageSender` | `Infrastructure/Notifications/MessageSenders.cs` | One adapter per channel and provider |
| `OutboxPasswordResetNotifier` | `Infrastructure/Notifications` | Reset codes by text, through the outbox |
| `NotificationOptions` | `Infrastructure/Notifications` | The `Notifications` settings |
| Migration `AddNotifications` | Infrastructure | `notifications` table with row-level security; `hospital_settings.send_reminders` |

## 15.2 Why an outbox

The service that books, moves or cancels an appointment adds its messages to the
same `DbContext` before it saves, so the change and its messages are committed
together ([ADR-0041](../decisions/0041-transactional-outbox-for-messages.md)):

- If the booking fails, no confirmation goes out; if it succeeds, its messages
  are never lost, even if the mail server is down at that moment.
- No request waits for a mail server, so a slow provider never slows the desk.
- Reminders are just messages with a later `send_after`; there is no separate
  job scheduler.

## 15.3 What is sent, and when

| Event | Messages | Called from |
| --- | --- | --- |
| Booked (online or desk) | Confirmation now; reminders at start − 24 h and start − 2 h | `PatientBookingService`, `DeskService` |
| Moved | Reminders still waiting are cancelled; "moved" notice now; new reminders | same |
| Cancelled | Reminders cancelled; cancellation notice now | same |
| Checked in, no-show (one or the end-of-day sweep) | Reminders still waiting are cancelled | `ClinicDeskService` |
| Visit signed | "Your visit summary is ready" now; with a follow-up date, "time to book your follow-up" at 09:00 local three days before it | `DoctorVisitService` |
| Password reset requested | The code by text, now, marked sensitive | `OutboxPasswordResetNotifier` |

Rules:

- **No late reminders.** A reminder whose time has already passed (a booking
  made for this afternoon) is not queued.
- **Reminders can be turned off** by the hospital (`sendReminders` in hospital
  settings, on by default) and by each patient (their "send me reminders"
  choice from Stage 2). Confirmations, moves and cancellations are always sent,
  because they tell the patient about a change.
- **Checked at sending time.** A reminder is skipped if the appointment is no
  longer booked; a follow-up reminder is skipped if the patient has already
  booked a later appointment with that doctor. Skipped messages keep the reason.
- **Channel.** Email when the patient record has an address, otherwise a text to
  its phone. Family members without their own phone use the account holder's.
- **Content.** The hospital, the doctor, the department and the local time,
  never the reason for the visit, a diagnosis or anything clinical, because a
  phone or inbox may be read by others ([ADR-0042](../decisions/0042-message-channels-and-content.md)).

## 15.4 The dispatcher

Every `PollSeconds` (15 by default), on every API instance:

1. In the system scope, open a transaction and select up to `BatchSize` (50)
   pending messages whose time has come, `ORDER BY send_after … FOR UPDATE SKIP
   LOCKED`. Rows another instance is working on are skipped, so nothing is sent
   twice, and there is no leader to elect.
2. For each, check it is still wanted (15.3), pick the sender for its channel,
   and send.
3. On success, mark it sent. On failure, record the error and try again after 1,
   2, 4 and 8 minutes; after 5 tries it is **failed**, and management can send it
   again from the outbox.
4. Save and commit. A full batch is followed at once by the next one.

A failure of one message never stops the batch. If the database is briefly
unavailable, the round is logged and the next tick tries again. Tests switch the
loop off (`DispatcherEnabled=false`) and call
`INotificationDispatcher.DispatchDueAsync(asOf)` themselves, choosing "now", so
reminders days ahead are tested without waiting.

## 15.5 Channels and providers

| Setting | Values | Default |
| --- | --- | --- |
| `Notifications:Email:Provider` | `Log` (server log), `Smtp` | `Log`; Docker Compose uses `Smtp` with Mailpit |
| `Notifications:Email:Host`, `Port`, `UseSsl`, `UserName`, `Password`, `FromAddress`, `FromName` | SMTP server | `localhost:1025`, no-reply@hms.local, "HMS" |
| `Notifications:Sms:Provider` | `Log` | `Log` |
| `Notifications:DispatcherEnabled`, `PollSeconds`, `BatchSize` | | `true`, 15, 50 |

Emails show the hospital as the sender's name ("City Hospital via HMS").
`LogMessageSender` writes the channel, the masked recipient and the subject;
outside Development it leaves the body out, because it may hold a name or a
code. Texts are logged until the hospital chooses an SMS or WhatsApp provider:
adding one is a new `IMessageSender` and a setting, with no change to the code
that queues messages. That needs the hospital's own account with the provider,
so it is not part of this work.

Locally, Docker Compose runs **Mailpit**, which catches every email; read them at
<http://localhost:8025>.

## 15.6 Sensitive messages

A password reset code is a secret. Its message is marked sensitive: the outbox
screen never shows its body, and once it is sent, given up or cancelled the body
is replaced by "(removed: it held a one-time code)". It cannot be sent again; the
person asks for a new code ([ADR-0043](../decisions/0043-sensitive-messages-are-wiped.md)).
This replaces Stage 2's `LoggingPasswordResetNotifier`.

## 15.7 Data

`notifications`: `id`, `hospital_id`, `kind`, `channel`, `recipient`, `subject`,
`body`, `is_sensitive`, `patient_id`, `appointment_id`, `visit_id`,
`send_after`, `status` (Pending, Sent, Failed, Cancelled, Skipped), `attempts`,
`last_error`, `created_at`, `sent_at`. Indexes: `ix_notifications_due` on
`send_after` where pending (the dispatcher's question), `appointment_id`, and
`(hospital_id, created_at)` for the outbox screen. Row-level security is forced.

## 15.8 Screens

| Path | Who | What |
| --- | --- | --- |
| `/{hospital}/messages` | Management | Every message, newest first, by status, with tries, the last error and "Send again" for failures |
| `/{hospital}/setup` | Management | "Send appointment reminders" switch |
| `/{hospital}/records/{id}` | Patient | "Send me appointment reminders" (from Stage 2) now takes effect |
