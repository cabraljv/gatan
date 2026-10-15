# ADR 0013: Replay-Based Saves with Versioned JSON

- Status: Accepted
- Date: 2026-10-15

## Context

Saves, replays, regression tests, bug reports, and future server persistence all need to capture a match. The engine is deterministic (ADR 0006).

## Decision

- A save is a header (schema version, seed, `RulesConfig`, seats, board generator) plus the ordered command log. Loading replays the log through the engine.
- Serialization uses JSON (Newtonsoft, Unity's standard package) with an explicit schema version on commands, events, and saves.
- Old saves are kept as migration tests when the schema changes.
- Optional state snapshots may be added later to speed up loading of long logs, without replacing the log as the source of truth.

## Consequences

- Save/load is tested by the same replay mechanism as golden replays.
- Any nondeterminism bug surfaces as a broken save, so it is caught early by simulator replay-hash invariants.
- Schema changes require migrations or explicit incompatibility handling.
