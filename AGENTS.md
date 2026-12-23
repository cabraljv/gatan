# Project Instructions

## Project

Gatan (code name Camitan) is a turn-based, hex-board strategy game (Catan is the design reference) presented as a living 2.5D diorama with Civilization VI–inspired lighting and camera. It runs in the browser (Unity Web) and on Windows, alone against 3 bots or online through `server/`; the architecture stays prepared for mobile. Releases are published at `gatan.cabraljv.dev` ([ADR 0022](.docs/adr/0022-releases-on-the-homelab.md)). Start with [.docs/design/00-overview.md](.docs/design/00-overview.md).

## Architecture (must follow)

- Modules are embedded UPM packages in `Packages/com.camitan.<name>/` ([ADR 0004](.docs/adr/0004-modular-upm-packages.md)). Each has `package.json`, `Runtime/` + `.asmdef`, tests, and its own `AGENTS.md`. Create modules with `scripts/new-module`.
- Layers, dependencies only pointing down: `foundation` → `game` → `bots` → `session` → `online` (pure) → `content`, `presentation.*` (Unity) → `App` (`Assets/Camitan/App`, composition root only). Forbidden references are listed in [.docs/architecture/layers-and-modules.md](.docs/architecture/layers-and-modules.md) and enforced by `tools/Camitan.ArchTests`.
- Pure modules never reference `UnityEngine`/`UnityEditor` (`noEngineReferences: true`), use C# 9 / `netstandard2.1`, and stay deterministic: no `System.Random`, no floats in rule logic, no iteration-order dependence, no wall-clock time or I/O.
- The game engine is command → validation → domain events ([ADR 0006](.docs/adr/0006-command-event-deterministic-engine.md)). Presentation only talks to `IGameSession`, consumes events through the animation queue, and never evaluates rules.
- Bots only see `PlayerView` and legal commands.
- Online, the server (`server/Camitan.Server`) is authoritative and sends each seat only what it may know ([ADR 0021](.docs/adr/0021-online-play.md)). Runtime code must also work in a browser: no threads, no blocking waits ([ADR 0020](.docs/adr/0020-web-player.md)).
- Separating rules from presentation is mandatory, not optional. Beyond the documented extension points, avoid abstractions without a concrete need.

## Workflow: TDD

- Red → green → refactor. Write the failing test first.
- Pure modules: `dotnet test` (tests live in each module's `Tests~/`). Unity modules: EditMode tests via the Unity CLI in batchmode.
- Run `scripts/test` (fast) before every commit; `scripts/test --full` adds Unity tests. The pre-commit hook runs the fast mode.
- Name rule tests after rule IDs from [.docs/design/01-game-rules.md](.docs/design/01-game-rules.md), e.g. `R-BLD-03_...`.
- Pure modules keep at least 90% line coverage. Warnings are errors.
- Simulator failures print a seed and command log: turn them into unit tests.
- Details: [.docs/architecture/testing-strategy.md](.docs/architecture/testing-strategy.md).

## Language and documentation

- Write source code, comments, identifiers, editor-facing text, and documentation in English. Player-facing text always goes through Unity Localization (PT-BR and EN).
- Use Camitan's own terminology ([.docs/glossary.md](.docs/glossary.md)). Never use "Catan" in code, assets, or UI ([ADR 0012](.docs/adr/0012-ip-safe-terminology.md)).
- Root and module `AGENTS.md` files stay concise (~60 lines); extended docs go in `.docs/` ([ADR 0014](.docs/adr/0014-documentation-conventions.md)).
- A change to a module's contract updates its `AGENTS.md` and `.docs/modules/<module>.md` in the same commit.
- Record durable decisions as ADRs in `.docs/adr/` (`NNNN-short-title.md`, with status, context, decision, consequences). Supersede, never rewrite, accepted ADRs.

## Unity project conventions

- Unity `6000.6.5f1` with URP. PC and mobile quality profiles are both maintained ([ADR 0003](.docs/adr/0003-platform-agnostic-targets.md)).
- Input uses Input System semantic actions with touch bindings; no hover-only interactions. UI uses UI Toolkit.
- Preserve Unity `.meta` files alongside every added or moved asset. Commit the asset and its `.meta` file together.
- Do not hand-edit `Packages/manifest.json`. Manage packages through Unity Package Manager or the Unity CLI's supported package workflows.
- Keep generated folders (`Library`, `Temp`, `Obj`, `Logs`, and build output) out of Git.

## Art

- Art is generated from source in `art/` (Blender Python scripts, 3D AI configs) and exported into `com.camitan.content` ([ADR 0009](.docs/adr/0009-art-as-code-pipeline.md)). Review with rendered turntable PNGs.
- Never commit API keys. They come from environment variables.

## Git and commit messages

- Use Conventional Commits: `type(scope): imperative summary`, for example `feat(game): validate settlement distance rule` or `docs(adr): record board rendering decision`.
- Keep commits focused and include all related Unity metadata.
- Do not commit machine-specific editor files or Unity-generated project files.
