# ADR 0006: Deterministic Command → Validation → Events Engine

- Status: Accepted
- Date: 2026-10-15

## Context

Animations need to know *what happened* and in what order. Bots need to know *what is legal* and to simulate futures. Multiplayer, saves, and bug reports need matches to be *reproducible*. Mixing rules with animation makes all of this untestable.

## Decision

- The engine accepts serializable **commands** (each carrying a `PlayerId`), validates them with per-command handlers, mutates the state, and emits an ordered list of immutable **domain events**. Invalid commands return `Rejected(reason)` and change nothing.
- `GameState` is a mutable, encapsulated class with a cheap `Clone()`. Only the engine mutates it.
- A seeded, fixed-algorithm RNG lives inside the state. Same seed + config + commands ⇒ same events and state on every runtime.
- `GetLegalCommands(seat)` is the single source of truth for UI highlighting and bots.
- Presentation consumes events through a queue and never evaluates rules.

See [../architecture/command-event-flow.md](../architecture/command-event-flow.md).

## Alternatives considered

- An immutable reducer (Redux style): elegant, but Unity lacks built-in immutable collections and allocation churn hurts bot search and frame times.
- Presentation diffing state: simpler at first, but makes sequencing animations ambiguous.

## Consequences

- Tests read as Given state / When command / Then events.
- Replays, saves, and multiplayer come from the same mechanism.
- Discipline required: no hidden nondeterminism in pure modules (checked by simulator replay-hash invariants).
