# ADR-0017: Documentation as Markdown in the repository, updated every stage

- **Status:** Accepted
- **Date:** 2026-12-20
- **Stage:** 0

## Context

The project owner asked for three documents that grow with the system: a
detailed technical document (every service, API, pattern), a document
explaining why each choice was made, and a user manual. Documentation that
lives apart from the code tends to fall behind it.

## Options considered

1. **Separate documents (Word, Google Docs, a wiki):** easy to format and
   share, but not reviewed with the code and soon out of date.
2. **Generated documentation only (OpenAPI, code comments):** always current for
   what it covers, but says nothing about architecture, reasons or how staff use
   the system.
3. **Markdown files in `docs/`, changed in the same pull request as the code,**
   plus generated OpenAPI for the exact API shape.

## Decision

Option 3: `docs/technical/`, `docs/decisions/`, `docs/user-manual/`. Every stage
updates all three; the pull request template has a checklist, and CONTRIBUTING
states the rule.

## Why

- Docs and code are reviewed together, so a reviewer can send back a stage whose
  docs are wrong.
- Markdown renders on GitHub, works in any editor, and can be exported (PDF,
  Word, a docs website) later without rewriting.
- The OpenAPI document and Scalar reference stay the exact, generated source for
  request and response shapes; the written API reference adds purpose, rules and
  examples.

## Consequences

- Each stage takes a little longer, by design.
- If the user manual is later needed as a polished PDF or a help site for
  hospital staff, it is generated from these files.
