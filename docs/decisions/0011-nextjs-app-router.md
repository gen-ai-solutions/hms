# ADR-0011: Next.js 16 App Router with Cache Components for the screens

- **Status:** Accepted; Cache Components replaced by [ADR-0019](0019-cache-components-off.md)
- **Date:** 2026-12-20
- **Stage:** 0

## Context

Five kinds of users (patient, doctor, manager, management, platform owner) need
screens that work on phones and desktops, load fast on slow connections, and
will later support Urdu. The plan chose Next.js (React, TypeScript) and
Tailwind CSS.

## Options considered

1. **React single-page app (Vite):** simple hosting, but every screen waits for
   JavaScript to load before showing anything, and API calls come straight from
   the browser.
2. **Next.js Pages Router:** mature, but the older model; new features target the
   App Router.
3. **Next.js App Router** with Server Components, Cache Components (opt-in
   caching) and partial prerendering.
4. **A separate mobile app:** not needed for the first version; the web app is
   mobile-first.

## Decision

Next.js 16 with the App Router, `cacheComponents: true` (nothing is cached
unless marked `"use cache"`), partial prerendering, TypeScript in strict mode,
Tailwind CSS 4, and `output: "standalone"` for the Docker image. System fonts
only.

## Why

- **Server Components** render on the server, so pages show content quickly on
  phones and API addresses and session handling stay off the device.
- **Cache Components** make caching explicit. For clinical and queue data,
  showing stale information by accident is worse than a slightly slower page,
  so "not cached unless we say so" is the safe default.
- **Partial prerendering** sends the page shell instantly and streams live data
  (queues, slots) into it.
- **Standalone output** gives a small container image with only the files the
  server needs.
- **System fonts** avoid a download at build time and on slow connections; an
  Urdu (Nastaliq) font is added with the Urdu screens.

## Consequences

- Components that need the browser (forms, clicks) are marked `"use client"`.
- Request-time data must sit inside `<Suspense>` with `connection()` or another
  request-time API, or the build fails, which catches mistakes early.
- Next.js generates `frontend/AGENTS.md` (notes for AI coding tools); it is kept
  as generated.
