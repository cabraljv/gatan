# ADR 0014: Documentation Conventions — AGENTS.md per Module and `.docs/`

- Status: Accepted
- Date: 2026-10-15

## Context

Most code is written by an agent that needs concise, local context per module, while humans need extended design and architecture documentation.

## Decision

- The root `AGENTS.md` holds the project map, dependency rules, workflow, and global conventions.
- Every module has its own `AGENTS.md` (about 60 lines max): purpose, can/cannot, public API, how to test, and links.
- Extended documentation lives in `.docs/` as Markdown with Mermaid diagrams: `design/`, `architecture/`, `modules/`, `guides/`, `adr/`, `glossary.md`.
- All documentation is written in English.
- A change to a module's contract updates its `AGENTS.md` and `.docs/modules/<module>.md` in the same commit.

## Consequences

- The agent loads only the context relevant to the module it is touching.
- Documentation drift is reviewable per commit.
