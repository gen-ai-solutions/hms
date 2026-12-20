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

## 5.3 Rendering model

Components are React **Server Components** unless they need the browser
(clicks, local state), in which case they start with `"use client"`.

`cacheComponents: true` turns on Next.js 16's Cache Components model:

- Nothing is cached unless code opts in with `"use cache"`.
- Routes are **partially prerendered**: the static shell is built at build time
  and sent instantly; parts that need request-time data stream in inside
  `<Suspense>` boundaries.

The home page shows this pattern:

```tsx
<Suspense fallback={<SystemStatusCard messages={messages.status} />}>   // "Checking…"
  <LiveSystemStatus />                                                 // streams in
</Suspense>
```

`LiveSystemStatus` calls `await connection()` first, which tells Next.js the
component depends on the live request, so it is never run at build time (when
the API may not exist). The build output marks `/` as `◐ Partial Prerender`.

## 5.4 Talking to the API

Two paths, both configured by `API_BASE_URL`:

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
