# ADR 0004: Modules as Embedded UPM Packages with Enforced Layering

- Status: Accepted
- Date: 2026-10-15

## Context

The game must scale to new boards, expansions, mobile, and a server. A layer-oriented folder structure in `Assets/` invites tangled dependencies and makes it hard for the agent and humans to reason about boundaries.

## Decision

- Each module is an embedded UPM package under `Packages/com.camitan.<name>/` containing `package.json`, `Runtime/` (with its `.asmdef`), tests, and an `AGENTS.md`.
- Layers: foundation → game → bots → session (pure), then content and presentation.* (Unity), then App (`Assets/Camitan/App`, composition root only).
- Dependencies only point down. `.asmdef` references enforce this at compile time, and `tools/Camitan.ArchTests` enforces the forbidden-dependency list.
- Modules are organized internally by feature folders.
- Expansions are new packages that use extension points (rules config, board layouts/generators, command handler registry, event presenter registry, visual themes) and never edit core modules.
- `scripts/new-module` generates the standard template.

See [../architecture/layers-and-modules.md](../architecture/layers-and-modules.md) and [../architecture/repository-layout.md](../architecture/repository-layout.md).

## Consequences

- More `.asmdef`/`package.json` files to maintain, mitigated by the scaffolding script.
- Clear ownership and testability per module, and a direct path to reuse pure modules on a server.
- Adding a cross-layer dependency requires an explicit decision.
