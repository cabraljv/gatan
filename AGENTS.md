# Project Instructions

## Project

Camitan is a playable prototype of a turn-based, Catan-inspired strategy game. It uses a 2.5D board presented as a detailed cartoon diorama, with Civilization as a visual presentation reference. The first playable slice should focus on resource production and trading, building, and expansion during one match.

## Language and documentation

- Write source code, comments, identifiers, editor-facing text, and documentation in English.
- Keep this file current when project-wide conventions or constraints change.
- Record durable technical decisions as Architecture Decision Records (ADRs) in `.docs/adr/`, using the `NNNN-short-title.md` naming pattern.
- Each ADR should state its status, context, decision, and consequences.

## Unity project conventions

- The project targets Windows desktop and uses Unity `6000.6.5f1` with URP.
- Keep gameplay rules and state transitions separate from scene presentation where practical; avoid adding abstractions before a concrete gameplay need exists.
- Preserve Unity `.meta` files alongside every added or moved asset. Commit the asset and its `.meta` file together.
- Do not hand-edit `Packages/manifest.json`. Manage packages through Unity Package Manager or the Unity CLI's supported package workflows.
- Keep generated folders (`Library`, `Temp`, `Obj`, `Logs`, and build output) out of Git.

## Git and commit messages

- Use Conventional Commits: `type(scope): imperative summary`, for example `feat(board): generate hex tiles` or `docs(adr): record board rendering decision`.
- Keep commits focused and include all related Unity metadata.
- Do not commit machine-specific editor files or generated project files.
