# Testing Strategy

Development is **test-driven** (red → green → refactor). The tooling is built first (roadmap M0) so the agent can verify every change without a human opening the editor.

## Test pyramid

| Layer | Tool | Scope | Speed | When it runs |
|---|---|---|---|---|
| 1. Unit | `dotnet test` + NUnit + Coverlet | Pure modules: foundation, game, bots, session | Seconds | Every change; pre-commit |
| 2. Simulation / fuzz | `tools/Camitan.Simulator` | Full seeded matches bot vs bot, checking invariants | Seconds (short batch) to minutes (long) | Short batch pre-commit; long batch on demand |
| Server | `server/Camitan.Server.Tests` | Queue, matches, and clocks with real clients in memory and simulated time; one pass over real sockets | Seconds | With layers 1 and 2 |
| 3. Unity integration | Unity Test Framework (EditMode) via the Unity CLI in batchmode | Unity adapters: event → presenter, input → command, theme resolution | ~1 min (editor startup) | `scripts/test --full`; before merging presentation work |
| Live inspection | Unity MCP connected to an open Editor | Hierarchy, console errors, running C# in the editor | Interactive | During presentation work |

**Deferred:** E2E PlayMode tests with screenshots. They return via an ADR once the presentation stabilizes.

Architecture rules are tested by `tools/Camitan.ArchTests` as part of layer 1.

## Simulator invariants (examples)

- No player ever holds a negative count of any resource.
- Bank + all hands = the configured total per resource, at every step.
- Pieces on the board + supply = the configured total per player.
- Every bot command was in `GetLegalCommands` and was accepted.
- Every match terminates within a maximum number of turns.
- Replaying the recorded command log reproduces the same final state hash.

A failure prints the **seed and command log** so it can be replayed and turned into a unit test.

## Quality gates

- `scripts/test` (PowerShell and bash):
  - default / `--fast`: layers 1 + 2 (short batch) + ArchTests
  - `--full`: adds layer 3 (Unity batchmode)
- Git `pre-commit` hook runs the fast mode.
- Coverage threshold: **90% line coverage** on pure modules. No coverage target for Unity modules; their adapters are tested directly.
- Warnings are errors in pure modules.
- CI: none yet (local repository). Scripts are written so they can become a pipeline unchanged.

## Conventions

- Test names reference rule IDs from [../design/01-game-rules.md](../design/01-game-rules.md) when applicable: `R-BLD-03_SettlementTooCloseIsRejected`.
- Arrange state with `GameStateBuilder` rather than playing many commands to reach it.
- Assert on **emitted events** first, then on state when needed.
- Fixed seeds in tests. Any test that depends on randomness must state its seed.
- Bot behavior tests are **tactical puzzles** (fixture + seed + iteration budget → expected command). Bot strength is checked by simulator tournaments, not unit tests.
- Golden replays (recorded command logs + expected final state hash) live with session tests and catch unintended rule changes.

## Running Unity tests from the CLI (reference)

```
Unity.exe -batchmode -projectPath <repo> -runTests -testPlatform EditMode -testResults <out>/editmode.xml -logFile <out>/editmode.log
```

`scripts/test --full` wraps this, parses the NUnit XML, and fails on any failure or on compile errors found in the log.
