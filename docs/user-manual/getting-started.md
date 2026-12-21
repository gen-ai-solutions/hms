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

The platform owner can log in now (see the [platform owner guide](platform-owner.md)).
Hospital logins arrive in **Stage 2**:
- Patients will sign up and log in with their **phone number and a password**.
- Staff accounts will be created by their hospital's management.
- After several wrong passwords an account is locked for a short time, to
  protect it.
- Staff are logged out after 30 minutes without activity.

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
