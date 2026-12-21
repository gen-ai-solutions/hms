# Platform owner guide

You run the HMS platform. You add and manage customer hospitals and see how the
platform is used. You never see any hospital's patient records: the system
does not let your account open them.

## Logging in

1. Open the platform login page: `/platform/login` on the platform's address
   (locally, http://localhost:3000/platform/login).
2. Enter your **mobile number** in any usual form (`0300 1234567`,
   `+92 300 1234567`) and your password.
3. Press **Log in**. You land on the **Hospitals** list.

Good to know:

- If you type a wrong password 5 times, your account locks for 15 minutes.
  Wait, then try again with the right password.
- If your account was set up with a temporary password, you are asked to choose
  your own before anything else.
- You are logged out after 30 minutes without activity, and after 12 hours in any
  case. Log in again to continue.
- **Log out** (top right) ends your session on the server straight away, on that
  device only.

## Changing your password

1. Choose **Account** in the top bar.
2. Enter your current password and a new one (at least 8 characters; a short
   sentence works well). Very common passwords and passwords containing your phone
   number are refused.
3. Press **Change password**. Any other device where you were logged in is logged
   out.

## Adding a hospital

1. On **Hospitals**, press **Add hospital**.
2. Fill in:
   - **Name**: as patients know it, for example "City Hospital Clifton".
   - **Address name**: the short name used in the hospital's web address, for
     example `city-hospital` gives `/city-hospital`. Use 3 to 40 lowercase
     letters, digits and single hyphens. **It cannot be changed later**, because
     links and reminder messages will contain it. Some names are reserved for the
     platform (such as `platform`, `api`, `admin`).
   - **Plan**: Basic, Standard or Premium (limits below).
   - **Time zone**: where the hospital works; `Asia/Karachi` unless it is
     elsewhere. Appointment times and reports use it.
   - Optional contact phone, email, address and city.
3. Press **Add hospital**. You see the new hospital's page with "Hospital added."

If the address name is already taken (by any hospital, including removed ones),
you are told so; choose another.

## Finding a hospital

The **Hospitals** list shows working hospitals, 25 per page.

- **Search** matches the name, address name or city (capitals don't matter).
- **Status** filter: All, Active, Paused or Removed. Removed hospitals only appear
  when you choose **Removed**.

## Editing a hospital

Open a hospital from the list. You can change its name, time zone and contact
details under **Details**, then **Save**. If someone else saved a change to the
same hospital at the same moment, you are asked to reload and try again, so
nobody's change is lost silently.

## Plans and limits

| Plan | Doctors | Staff accounts | Appointments per month |
| --- | --- | --- | --- |
| Basic | 10 | 25 | 3,000 |
| Standard | 50 | 120 | 20,000 |
| Premium | no limit | no limit | no limit |

Under **Plan and limits** you can change the plan, and set different limits for
this hospital only (for example a pilot customer). Leave a limit empty for "no
limit", or tick **Use the plan's default limits**. The doctor limit cannot be
higher than the staff limit, because every doctor is a staff account. Limits are
checked when the hospital adds doctors and staff (Stage 2 and 3) and books
appointments (Stage 4).

## Pausing, resuming and removing

Under **Status** on a hospital's page:

| Action | What happens | Can be undone? |
| --- | --- | --- |
| **Pause hospital** | Nobody at the hospital can log in or book; its public page says the service is paused. Nothing is deleted. Use it for an unpaid plan or a security concern. | Yes: **Resume hospital** |
| **Resume hospital** | Everything works again exactly as before. | |
| **Remove hospital** | The hospital leaves the platform: its address stops working and cannot be reused. Its records are **kept** for legal retention, never deleted by the app. | No |

Each action asks you to confirm first.

## Each hospital's public page

**Open public page** on a hospital's page shows what patients see at its address:
the name, city, departments and contact details.

## Giving a hospital its management account

A new hospital cannot be used until it has a management account.

1. Open the hospital and find **Management accounts**.
2. Enter the person's name and **mobile number**, then **Add management account**.
3. HMS shows a **temporary password once**. Give it to them in person or by
   phone. They must choose their own password at first login, then they add the
   rest of the hospital's staff themselves.

Accounts can only be added to an active hospital, and they count toward the
plan's staff limit. You can add more than one, for example a deputy. This is
the only thing you can do inside a hospital; you cannot see its patients.

## The dashboard (Stage 8)

**Dashboard** in the top bar shows how hospitals use their plans:

- Totals: hospitals (and how many are active), appointments this month (and
  last month), and patients across the platform.
- **Near their limits:** hospitals at 80% or more of any plan limit (monthly
  appointments, staff or doctors), closest first. Talk to them about a plan
  change before bookings or new staff accounts are refused.
- Every hospital: plan, appointments this month against the monthly limit, staff
  and doctors against their limits, patients, and the last time any of its staff
  logged in. A hospital that has not logged in for a while may need a call.

Each hospital's month is its own local calendar month, and cancelled
appointments do not count, exactly as the plan limit counts them. The dashboard
shows counts only: you never see patients' names or records.

## Two-step login (Stage 9)

Turn on two-step login under **Account → Two-step login** before the first hospital
goes live (see [Getting started](getting-started.md#two-step-login-everyone)). There
is nobody above you who can turn it off, so keep your recovery codes printed and
stored safely away from your phone, and renew them if you use any.

## Before the first hospital goes live

The [go-live checklist](../technical/18-operations-and-go-live.md#187-go-live-checklist-first-hospital)
lists what to settle first: hosting, an email and SMS provider, backups and a
restore drill, and two-step login for you and each hospital's management. These
are choices for you to make; nothing has been bought or signed up for.
