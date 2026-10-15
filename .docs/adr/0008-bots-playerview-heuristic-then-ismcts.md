# ADR 0008: Fair Bots via PlayerView, Heuristic First, Then ISMCTS

- Status: Accepted
- Date: 2026-10-15

## Context

Bots must be smart, adapt within a match, and never cheat. The game has hidden information (hands, development deck).

## Decision

- Bots receive only a `PlayerView` and the legal command list, through `IBotStrategy.Decide`.
- Stage 1: a weighted heuristic bot (fast, testable, unblocks the simulator).
- Stage 2: ISMCTS using determinization of hidden information, guided by the heuristic, with an opponent model (card tracker) built from public events.
- Difficulty maps to the search budget and opponent-model fidelity. Personalities are weight presets.
- Bots run off the main thread inside the session, with a minimum visible thinking time.
- Tested by tactical puzzles (unit), legality fuzzing, and strength tournaments (simulator).
- Cross-match adaptation (player profile) is post-v1.

See [../design/02-bots-ai.md](../design/02-bots-ai.md).

## Consequences

- Significant AI work in v1, staged to reduce risk.
- `PlayerView` doubles as the future network projection.
- Bot decisions are reproducible under an iteration budget, enabling deterministic tests.
