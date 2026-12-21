# Getting started

## Opening HMS

HMS runs in a web browser; there is nothing to install.

- **Today (Stage 0):** the system runs on a developer's computer at
  `http://localhost:3000` (see the README for how to start it).
- **Each hospital has its own address** on the platform, for example
  `/city-hospital`. Patients and staff use their hospital's address. (At go-live
  this can also be a subdomain such as `city-hospital.<platform address>`.)
- **The platform owner** uses `/platform`.

Supported browsers: the current versions of Chrome, Edge, Firefox and Safari,
on computers, tablets and phones.

## The home screen (available now)

When you open HMS you see:

1. **The header** with the HMS name.
2. **A short description** of the system.
3. **The System status card**, which shows whether the system is working:

| What it says | Meaning | What to do |
| --- | --- | --- |
| Checking… | HMS is asking the server | Wait a moment |
| API: **Connected**, Database: **Healthy** | Everything is working | Nothing |
| API: **Connected**, Database: **Not healthy** | The server is up but cannot reach its data | Tell your system administrator |
| API: **Not reachable** | The server is not answering | Try again shortly; if it continues, tell your system administrator |
| Version | Which build is running | Mention it when reporting a problem |

## Language

HMS is in English today. Urdu screens, written right to left, are planned and
will be added together with the Urdu voice feature. You will then be able to
choose your language.

## A hospital's public page (available now)

Opening a hospital's address shows its name, city, departments and contact
details. If the hospital's service is paused you see "Service paused"; if the
address is wrong you see "Hospital not found".

## Logging in

Everyone logs in with their **mobile number and a password** on their
hospital's page (the platform owner at `/platform/login`).
- Patients create their own account ([patient guide](patient.md)).
- Staff accounts are created by the hospital's management, with a temporary
  password that must be changed at first login.
- After 5 wrong passwords an account is locked for 15 minutes, to protect it.
- Staff are logged out after 30 minutes without activity, patients after 8 hours.
- An account works only at its own hospital.
- Too many attempts in a short time from one connection are paused for a few
  minutes ("Too many attempts"). Wait and try again.

## Two-step login (everyone)

Two-step login keeps your account safe even if someone learns your password:
after the password, HMS asks for a 6-digit code from an app on your phone. It is
recommended for everyone, and asked of management and the platform owner.

**Setting it up**

1. Install an authenticator app on your phone, such as Google Authenticator or
   Microsoft Authenticator.
2. In HMS open **Account** (top bar), then **Set up two-step login**, and choose
   **Set up two-step login**.
3. In the app, scan the QR code on the screen, or add an account by hand and type
   the **key**. On the phone itself you can choose **Open in authenticator app**.
4. Type the 6-digit code the app shows and choose **Turn on two-step login**.
5. HMS shows **10 recovery codes once**. Write them down or print them, and keep
   them somewhere safe, away from your phone. Each one logs you in once if you lose
   your phone.

Turning it on logs you out on your other devices.

**Logging in** with it on: enter your phone number and password as usual, then the
code your app shows now. Codes change every 30 seconds; if one is refused, check
the time on your phone is set automatically and type the newest code. Each code
works once. After 5 wrong codes the account is locked for 15 minutes.

**Lost your phone?** Enter a recovery code instead of the app's code (with or
without the dash). Then set up the app on your new phone: on **Account → Two-step
login**, turn it off with your password and set it up again. Staff without their
recovery codes can ask management to turn two-step login off for them. Patients
can ask the hospital's front desk for a new password in person; that also turns
two-step login off, and they can set it up again.

**New recovery codes**: on the same page, enter your password and choose **Get new
recovery codes**. The old ones stop working.

## Getting help

- Patients: contact the hospital's front desk.
- Hospital staff: contact your hospital's management.
- Hospital management: contact the platform owner.

When reporting a problem, say what you were doing, what you saw, and the time.
Never send patient details by email or chat to report a problem.

## Your data

HMS stores health information. Each hospital's data is kept separate from every
other hospital's, each role sees only what its job needs, and every look at a
patient record is recorded (from Stage 2).
