# Layers and Modules

## Principles

1. **Modules are self-contained.** Each module holds its code, tests, `AGENTS.md`, and public contract in one place.
2. **Dependencies only point down**, enforced by `.asmdef` references (the compiler) and by `tools/Camitan.ArchTests` (a test that fails on forbidden references).
3. **Feature folders inside modules** (vertical slices), not folders by file type.
4. **Expansions plug in; they never edit the core.**

## Layer diagram

```mermaid
graph TD
  App["App (Assets/Camitan/App)<br/>composition root, scenes"] --> PBoard
  App --> PUI
  App --> PAudio
  App --> Session
  App --> Online
  PBoard["presentation.board<br/>board view, camera, input, animation queue"] --> Session
  PBoard --> Content["content<br/>visual themes, prefabs, generated art"]
  PAudio["presentation.audio<br/>sound cues, voices, ambience"] --> Game
  PAudio --> Content
  PUI["presentation.ui<br/>UI Toolkit screens, localization"] --> Session
  PUI --> Content
  Online["online<br/>protocol, client, remote session"] --> Session
  Server["server/Camitan.Server<br/>ASP.NET Core, not in Unity"] --> Online
  Session["session<br/>IGameSession, view projection, save/replay"] --> Game
  Session --> Bots
  Bots["bots<br/>heuristic, ISMCTS, opponent model"] --> Game
  Game["game<br/>rules by feature"] --> Foundation
  Foundation["foundation<br/>hex math, RNG, Result, serialization primitives"]
```

## Module catalog

| Module (package) | Kind | Responsibility | May depend on |
|---|---|---|---|
| `com.camitan.foundation` | Pure | Hex coordinates and topology math, deterministic RNG, `Result`, IDs, serialization primitives | nothing |
| `com.camitan.game` | Pure | Game state, commands, events, rule handlers, `GetLegalCommands`, `PlayerView` contract, `RulesConfig`, board layouts and generators | foundation |
| `com.camitan.bots` | Pure | `IBotStrategy`, heuristic engine, ISMCTS, opponent model, personalities | foundation, game |
| `com.camitan.session` | Pure | `IGameSession`, `LocalGameSession`, bot scheduling, viewer-scoped `PlayerView` projection, save/load (replay), serialization | foundation, game, bots |
| `com.camitan.online` | Pure | Online protocol, `OnlineClient`, `RemoteGameSession`, WebSocket transports | foundation, game, session |
| `com.camitan.content` | Unity | Visual Theme assets, prefabs, materials, imported generated art | — (data only) |
| `com.camitan.presentation.board` | Unity | Procedural board meshes, camera rig, input action maps, legal-move highlighting, event → sequence presenters, animation queue | session, game (read-only contracts), content |
| `com.camitan.presentation.ui` | Unity | UI Toolkit screens (main menu, new game, options, HUD, trade and card flows, pause, game over), theme, localization tables | session, game (read-only contracts), content (icon textures) |
| `com.camitan.presentation.audio` | Unity | Sound cue per game event, voice pool, sea ambience | game (read-only contracts), content (sound theme) |
| `App` (`Assets/Camitan/App`) | Unity | Bootstrap, dependency wiring, scenes, project settings glue | everything above |

**Pure** means the `.asmdef` sets `noEngineReferences: true`, and the code compiles under `netstandard2.1` / C# 9 outside Unity.

`PlayerView` is an immutable public contract owned by `game`. `session` projects it for a specific viewer; `bots` consumes it with legal commands and never depends on the higher session package.

### Forbidden dependencies (checked by ArchTests)

- Any pure module → `UnityEngine` / `UnityEditor`.
- `game` → `bots` or `session`.
- `presentation.*` → `bots` (the presentation never talks to bots directly; it goes through the session).
- `presentation.board`, `presentation.ui`, and `presentation.audio` → each other (they coordinate through session events or App-level wiring).
- `online` → `bots`, `content`, or `presentation.*`; `presentation.*` and every lower layer → `online` (the app connects them).
- Any module → `App`.

## Extension points

Future boards and expansions are new packages that register through these seams:

| Seam | Purpose |
|---|---|
| `RulesConfig` | Numeric rules and deck composition (data) |
| `BoardLayout` / `IBoardGenerator` | New board shapes and distribution algorithms |
| Command handler registry | New commands and rule handlers (e.g. ships), registered by feature modules |
| Event presenter registry | Presentation sequences for new events |
| Visual Theme | Visuals for new terrains, pieces, and productions |

Example: a future `com.camitan.expansion.seafarers` adds terrains, a layout, ship commands, handlers, and presenters, with no edits to `com.camitan.game`.

## Pure-module constraints

Determinism and cross-runtime portability (Unity Mono/IL2CPP and server .NET) require:

- **No `System.Random`** (its algorithm differs across runtimes). Use the foundation RNG (a fixed algorithm such as xoshiro/PCG), stored in game state.
- **No floating point in rule logic.** Use integers.
- **No reliance on `Dictionary`/`HashSet` iteration order** for anything that affects outcomes. Use ordered collections or sort explicitly.
- **No wall-clock time, threads, or I/O** inside `game`. Bots may use time budgets, but their output must be reproducible when running on an iteration budget (used in tests).
- C# 9 language features only (Unity 6 limit). Provide an `IsExternalInit` shim if `init`/records are used.
