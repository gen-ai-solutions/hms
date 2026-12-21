# 5. Frontend

The web app in `frontend/`: every screen for every role, in one Next.js app.
Why Next.js: [ADR-0011](../decisions/0011-nextjs-app-router.md).

## 5.1 Stack

| Item | Version | Notes |
| --- | --- | --- |
| Next.js | 16.5 | App Router, Cache Components, partial prerendering, Turbopack |
| React | 19.3 | Server Components by default |
| TypeScript | 5, `strict` | |
| Tailwind CSS | 4.3 | Loaded through the Turbopack CSS loader |
| Vitest + Testing Library | 5.1 / 16.3 | Unit and component tests in jsdom |
| ESLint | 10 with `eslint-config-next` | Core Web Vitals and TypeScript rules |
| Node.js | 24 (Docker, CI); 22 or later locally | `.nvmrc` = 24 |

## 5.2 Folder structure

```
frontend/
├── src/
│   ├── app/                      routes (App Router)
│   │   ├── layout.tsx            <html lang dir>, metadata, global CSS
│   │   ├── page.tsx              home screen (/)
│   │   └── globals.css           Tailwind import, theme tokens, system fonts
│   ├── components/
│   │   └── SystemStatusCard.tsx  presentational status card (+ .test.tsx)
│   ├── i18n/
│   │   ├── config.ts             locales, text direction (+ .test.ts)
│   │   ├── index.ts              getMessages(), re-exports
│   │   └── messages/en.ts        every English string; defines the Messages type
│   └── lib/
│       └── system-status.ts      reads API health and version (+ .test.ts)
├── public/robots.txt             keep the app out of search engines
├── next.config.ts                standalone output, API forwarding, CSS loader
├── vitest.config.mts, vitest.setup.ts
├── Dockerfile, .dockerignore
└── package.json, package-lock.json, .nvmrc
```

From Stage 2 each role gets its own route group (for example `app/(patient)/`,
`app/(doctor)/`, `app/(manager)/`, `app/(management)/`, `app/(platform)/`) with
its own layout and navigation.

## 5.2.1 Screens (Stage 1)

| Route | Who | What |
| --- | --- | --- |
| `/` | Anyone | Product home with system status; link to platform login |
| `/platform/login` | Platform owner | Phone and password |
| `/platform/hospitals` | Platform owner | List with search, status filter and paging |
| `/platform/hospitals/new` | Platform owner | Add a hospital |
| `/platform/hospitals/[id]` | Platform owner | Details form, plan and limits form, pause / resume / remove (each confirmed) |
| `/platform/account/password` | Platform owner | Change password (forced first when the password is temporary) |
| `/[hospital]` | Anyone | Hospital public page: name, city, departments, contact; "service paused" or "hospital not found" states |

Shared pieces: `components/ui` (cards, fields with accessible errors, tables,
badges, alerts, `SubmitButton` that disables itself while sending and can ask
for confirmation), `components/auth` (login and change-password forms reused by
every area), `components/platform` (hospital forms and status badge).

## 5.2.2 Screens (Stage 2)

Listed in [chapter 10, section 10.9](10-accounts-patients-and-audit.md#109-screens).
Pages inside a hospital live in `app/[hospital]/(app)/` with one layout that
requires a signed-in user of that hospital and builds the menu from the role.
`lib/session.ts` has `requireHospitalUser(slug, { roles })`, which sends people
to the login, the forced password change, or their home when a page is not for
their role (the API checks again). Server actions in `app/[hospital]/actions.ts`
take the hospital's address name first, so each hospital's own session cookie is
used. Temporary passwords come back in `FormState.data` and are shown once.

## 5.2.3 Screens (Stage 3)

Listed in [chapter 11, section 11.7](11-hospital-setup.md#117-screens). Server
actions are in `app/[hospital]/setup-actions.ts`. `components/ui/ActionForm`
wraps any server-action form (message, submit button, field errors through a
render function). `HoursEditor` edits weekly periods and posts them as JSON;
`lib/hours.ts` reads them back safely.

## 5.2.4 Screens (Stage 4)

Listed in [chapter 12, section 12.8](12-booking.md#128-screens). Server actions
are in `app/[hospital]/booking-actions.ts`; `lib/patient-form.ts` reads the
patient details form for both the patient's own screens and the desk.
`SlotPicker` is a radio group grouped by day. Forms that pass render functions
to `ActionForm` live in client components (`BookingForms.tsx`), because a
Server Component cannot pass a function to a client component.

## 5.2.5 Screens (Stage 5)

Listed in [chapter 13, section 13.7](13-clinic-day.md#137-screens). Server
actions are in `app/[hospital]/clinic-actions.ts`; forms in
`components/hospital/ClinicForms.tsx`; queue lines and "now seeing" in
`QueueBits.tsx`. `AutoRefresh` re-reads a page on a timer for screens left open
all day. `lib/format.ts` gained `localToday` (today in the hospital's zone, not
the device's) and `minutesSince`.

## 5.2.6 Screens (Stage 6)

Listed in [chapter 14, section 14.9](14-visit-record.md#149-screens). Server
actions are in `app/[hospital]/visit-actions.ts`. `VisitEditor` holds the draft
in the browser and posts it as JSON (`lib/visit-form.ts` parses it, tested);
two submit buttons (`intent` = save or sign) share one form. `VisitBody` and
`PatientBanner` are shared by the doctor's and the patient's pages; the clinical
notes are passed only on doctors' pages. `PrintButton` prints the patient's
summary.

## 5.2.7 Screens (Stage 7)

`/{hospital}/messages` (management's outbox, actions in
`app/[hospital]/message-actions.ts`) and the reminders switch in hospital setup
([chapter 15.8](15-reminders-and-messages.md#158-screens)).

## 5.2.8 Screens (Stage 8)

`/{hospital}/reports` (management and managers: today, the week ahead, the
period's figures by doctor, department and day, fees by method) with a date and
department filter sent as a plain `GET` form, so a report can be bookmarked.
**Download CSV** links to `/{hospital}/reports/export`, a route handler that
fetches the file with the hospital session (`apiDownload` in `lib/api/server.ts`)
and passes it through, because the browser never calls the API directly.
`/platform/dashboard` shows the platform owner's usage report. `Stat` and `Bar`
in `components/hospital/ReportBits.tsx` draw headline numbers and simple bars;
each bar sits beside its number and is hidden from screen readers.
`formatPercent` shows 0 to 1 rates as whole percentages and missing rates as a
dash ([chapter 16](16-dashboards-and-reports.md)).

## 5.2.9 Screens (Stage 9)

The login form (`components/auth/LoginForm.tsx`) handles both steps;
`lib/login-flow.ts` holds the shared logic for the platform and hospitals.
`/{hospital}/account/two-step` and `/platform/account/two-step` set up two-step
login (`components/auth/TwoStepPage.tsx`, `TwoStepSettings.tsx`, actions in
`app/two-step-actions.ts`). The QR code is drawn on the Next.js server with the
`qrcode` package, so the key never leaves for a QR service. Staff pages show who
uses two-step login and let management turn it off. `next.config.ts` sends the
security headers and content security policy on every page; `apiFetch` passes the
browser's address to the API only when `TRUST_PROXY=true` ([chapter 17](17-security-hardening.md)).

## 5.3 Rendering model

Components are React **Server Components** unless they need the browser
(clicks, local state), in which case they start with `"use client"`.

Cache Components is **off** since Stage 1 ([ADR-0019](../decisions/0019-cache-components-off.md)):
pages that read the session render per request, and `fetch` is never cached
unless code asks. The home page still streams its status card:

```tsx
<Suspense fallback={<SystemStatusCard messages={messages.status} />}>   // "Checking…"
  <LiveSystemStatus />                                                 // streams in
</Suspense>
```

`LiveSystemStatus` calls `await connection()` first, so it never runs at build
time (when the API may not exist).

## 5.4 Talking to the API

All screens use `src/lib/api/server.ts` (server-only):

| Function | Purpose |
| --- | --- |
| `apiFetch<T>(path, { method, body, session, storeSession })` | Calls the API from the Next.js server. `session` forwards that area's cookie; `storeSession` copies a new session cookie onto the browser (login, password change). Failures throw `ApiError` carrying the problem (`status`, `code`, `title`, field `errors`); an unreachable API becomes `code: "api_unreachable"`. 15-second timeout, never cached. |
| `apiFetchOrNull<T>` | Same, but `401` and `404` return `null` (for "is anyone signed in?" and "does this exist?") |
| `clearSession(area)` | Removes the area's cookie (logout) |

`src/lib/api/cookies.ts` names the browser cookie per area: `hms_s_platform`
(path `/platform`) and `hms_s_<hospital>` (path `/<hospital>`)
([ADR-0022](../decisions/0022-server-side-sessions.md)).
`src/lib/session.ts` is the data-access layer for "who is signed in"
(`getPlatformUser`, `requirePlatformUser`). `src/lib/hospital.ts` looks up the
hospital for a URL once per request.

Server actions (`app/platform/actions.ts`) read form fields with
`src/lib/forms.ts` (`text` trims, `raw` keeps passwords exact, `int`, `bool`),
call the API, and return a `FormState` (`ok`, `message`, `fieldErrors`) that the
client form shows next to each field. Redirects happen only after success,
outside the error handling.

Two paths reach the API, both configured by `API_BASE_URL`:

| From | How | Example |
| --- | --- | --- |
| Server code (Server Components, later Server Actions) | Direct `fetch` to `API_BASE_URL` | `getSystemStatus()` |
| Browser | Relative URL on the web app's own origin; `next.config.ts` rewrites forward it to the API | `fetch("/api/v1/system/info")` |

Rewrites in `next.config.ts`:

| Source | Destination |
| --- | --- |
| `/api/:path*` | `${API_BASE_URL}/api/:path*` |
| `/health/:path*` | `${API_BASE_URL}/health/:path*` |

Rewrites are computed when `next build` runs and saved in the build output, so a
production image must be **built** with the right `API_BASE_URL` (the
Dockerfile takes it as a build argument; Compose passes `http://api:8080`).
Decision: [ADR-0012](../decisions/0012-single-origin-via-rewrites.md).

### `lib/system-status.ts`

| Export | Description |
| --- | --- |
| `type SystemStatus` | `{ api: "online", version, database: "healthy" \| "unhealthy" \| "unknown" }` or `{ api: "offline" }` |
| `apiBaseUrl()` | `process.env.API_BASE_URL` or `http://localhost:5080` |
| `getSystemStatus(baseUrl?, fetchFn?)` | Calls `/api/v1/system/info` and `/health/ready` in parallel, 3-second timeout each. **Never throws**: any failure gives `{ api: "offline" }` so the page always renders. Reads the database result from the readiness body even on `503`. `fetchFn` is injectable for tests. |

## 5.5 Components

### `SystemStatusCard`

Purely presentational: it receives `status` (or nothing while loading) and the
`status` messages, and renders. Keeping data fetching out of it makes it trivial
to test every state.

| Prop | Type | Meaning |
| --- | --- | --- |
| `status` | `SystemStatus \| undefined` | `undefined` shows "Checking…" (a `role="status"` live region) |
| `messages` | `Messages["status"]` | Text to show |

States: loading; online (API badge, database badge, version); offline (API
badge only). Badges use colour **and** text, so they work for colour-blind
users. The version is always shown left-to-right (`dir="ltr"`), even on an Urdu
screen.

## 5.6 Internationalization (English now, ready for Urdu)

Decision: [ADR-0013](../decisions/0013-i18n-ready-from-day-one.md).

- `i18n/config.ts` declares the locales: `en` (left-to-right, enabled) and `ur`
  (right-to-left, not yet enabled). Helpers: `directionOf(locale)`,
  `isLocale(value)`, `enabledLocales`, `defaultLocale`.
- `i18n/messages/en.ts` holds every visible string. Its shape defines the
  `Messages` type; an Urdu file must match it exactly or TypeScript fails.
- `getMessages(locale)` returns the catalog for a locale and falls back to
  English when a locale has none yet.
- `layout.tsx` sets `<html lang dir>` from the locale, so switching to Urdu
  flips the whole layout.
- Components use **logical** Tailwind classes (`ms-*`, `ps-*`, `text-start`)
  instead of left/right ones, so they mirror correctly in right-to-left.

To add Urdu later: create `messages/ur.ts` typed as `Messages`, add it to
`catalogs` in `i18n/index.ts`, set `enabled: true`, add a Nastaliq font for
`dir="rtl"`, and add a way to choose the language.

## 5.7 Styling

- Tailwind CSS 4 utility classes; theme tokens in `globals.css` (`--background`,
  `--foreground`, fonts).
- Light and dark mode follow the device setting (`prefers-color-scheme`).
- **System fonts** only: nothing to download at build time or on slow phone
  connections. Urdu screens will add a Nastaliq web font.
- Mobile-first layouts; every screen must work on a phone.

## 5.8 Scripts

| Command | What it does |
| --- | --- |
| `npm run dev` | Development server on port 3000 with hot reload |
| `npm run build` | Production build (`.next/standalone`) |
| `npm start` | Runs a production build |
| `npm test` | Vitest, once |
| `npm run test:watch` | Vitest in watch mode |
| `npm run lint` | ESLint |
| `npm run typecheck` | Generates Next.js route types, then `tsc --noEmit` |

`frontend/AGENTS.md` is written by Next.js itself (tooling notes for AI coding
assistants) and is kept as generated.

## 5.9 Docker image

`frontend/Dockerfile`, three stages on `node:24-alpine`:

1. `deps`: `npm ci` from the lockfile.
2. `build`: `npm run build` with `API_BASE_URL` (build argument).
3. `runtime`: copies only `.next/standalone`, `.next/static` and `public`; runs
   `node server.js` as the unprivileged `node` user on port 3000.
