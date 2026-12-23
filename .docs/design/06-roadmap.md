# Roadmap

- Status: M0–M7 complete — first playable graybox; M8 in progress (3D models done); M9 planned

Development is test-driven. **Tooling comes first**: before any game rule exists, every test layer must run end to end with a trivial test, so every later change is verifiable by the agent.

## M0 — Walking skeleton (tooling) — Complete

Goal: every layer of the test pyramid and the art loop runs with a trivial case.

- `Directory.Build.props`, `Camitan.Dotnet.slnx`, and `scripts/new-module` (module scaffolding).
- `com.camitan.foundation` package with `Tests~/` running under `dotnet test`, with coverage (Coverlet) and a threshold.
- A trivial `Noop` command → event path through a minimal `game` and `session`.
- `tools/Camitan.Simulator` runs N seeded matches of the trivial game and checks an invariant.
- `tools/Camitan.ArchTests` fails on a forbidden assembly reference.
- A Unity EditMode test runs in batchmode via the Unity CLI, asserting that the `Noop` event spawns a cube.
- Unity MCP is configured for live inspection.
- `scripts/test` (ps1 + sh) with fast and full modes, plus a `pre-commit` hook running the fast mode.
- Blender is installed and `art/blender` renders a turntable PNG of a test cube.

Exit: `scripts/test --full` is green and the agent can see a rendered PNG.

## M1 — Board — Complete

Hex math and topology (axial coordinates, derived vertices and edges), `BoardLayout`, the *Starter* and *Balanced Random* generators, and the board invariants (R-BRD-*).

## M2 — Setup, turns, and production — Complete

Seats, the snake setup (R-SET-*), turn flow (R-TRN-*), dice, production, and bank shortage (R-PRD-*).

## M3 — Building and maritime trade — Complete

Costs, placement rules, the distance rule, supply limits (R-BLD-*), and bank and harbor trades (R-TRD-03).

## M4 — Bandit, development cards, and victory — Complete

The 7 flow and discards (R-ROB-*), the development deck and cards (R-DEV-*), longest road, largest army, and victory (R-VIC-*). Domestic trade (R-TRD-*).

## M5 — Session, views, and saves — Complete

`IGameSession`/`LocalGameSession`, the `PlayerView` projection, `GetLegalCommands` completeness, JSON serialization with schema version, and save/load by replay. Golden replay tests.

## M6 — Heuristic bots — Complete

`IBotStrategy`, the heuristic engine, trade negotiation, and tactical puzzle tests. Simulator fuzz becomes a full-game fuzz across thousands of seeds.

## M7 — Graybox presentation — Complete

The board view (procedural hex meshes), the camera, input action maps, legal-move highlighting, the event animation queue with speed controls, UI Toolkit HUD and flows, and localization (PT-BR and EN).

Exit (**first playable**): a full graybox match, 1 human vs 3 heuristic bots, on Windows.

## M8 — Art pipeline and look — In progress

URP lighting and post stack, procedural terrain art, Blender-generated buildings and props, the characters pipeline (choose a provider via ADR), and the final Visual Theme with production choreography.

Done:

- `com.camitan.content` with the `VisualTheme`, `Camitan/ToonLit` and `Camitan/StylizedWater` shaders, and the FBX import contract ([ADR 0016](../adr/0016-vertex-colored-toon-models.md)).
- Blender generators (`art/blender/build_all.py`) for 18 terrain tiles (forests, pastures with sheep, wheat fields with windmill/barn, clay hills with kilns, mountains with mines, desert), settlement, city, road, bandit, harbor, and number tokens, with review renders in `art/renders/`.
- Themed `BoardView` rendering (tiles, tokens, harbors, sea, player-tinted pieces) and a sample scene with warm soft-shadowed key light, fog, and a post-processing volume.

Remaining: tilt-shift depth of field and edge haze, building/road choreography, characters pipeline, production animations, and highlight markers styled for the diorama.

## M9 — Smart bots

The opponent model (card tracker), ISMCTS, difficulty budgets, personalities, and strength regression tournaments.

Exit (**v1**): a polished single-player match vs adaptive bots, Windows build, with an Android smoke build passing.

## Post-v1 backlog

- Cross-match bot adaptation (player profile)
- E2E PlayMode tests with screenshots
- Mobile release (Android / iOS)
- Online multiplayer: asynchronous play, persistence, and accounts (real-time matches are done, ADR 0021)
- New board layouts, 5–6 players, expansions as plug-in packages
- Audio direction
