# ADR-0013: Build for Urdu and right-to-left from day one

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

The plan ships English screens first and adds Urdu screens alongside the Urdu
voice feature. Urdu is written right-to-left. Retrofitting translations and
mirrored layouts into dozens of finished screens is slow and error-prone.

## Options considered

1. **English only now, translate later:** fastest today; later every screen
   must be revisited to pull out text and fix left/right layout.
2. **A full i18n library now (for example next-intl):** locale routing, plural
   rules and formatting from day one, but more setup and decisions than one
   language needs today.
3. **A small typed message catalog now, with right-to-left support built in;
   adopt a library when Urdu screens are switched on if we need its extras.**

## Decision

Option 3:

- every visible string lives in `src/i18n/messages/en.ts`, never inline;
- the catalog's shape is a TypeScript type, so the Urdu catalog must have every key;
- `src/i18n/config.ts` declares `en` (left-to-right, enabled) and `ur`
  (right-to-left, not yet enabled);
- `<html lang dir>` comes from the locale;
- components use logical Tailwind classes (`ms-*`, `ps-*`, `text-start`).

## Why

- The two expensive parts of adding a language (finding every string and
  making layouts mirror) are handled from the first screen.
- No dependency or routing scheme is committed to before we know what the Urdu
  screens need (for example, whether language is chosen per user or per URL).
- TypeScript catches a missing translation at build time.

## Consequences

- Contributors must add text to the catalog and use logical classes; this is
  in CONTRIBUTING and review checks it.
- When Urdu is switched on, we decide between keeping this catalog or moving to
  a library, and record that in a new ADR. Either way the strings are already
  in one place.
