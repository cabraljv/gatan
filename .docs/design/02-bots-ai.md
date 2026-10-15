# Bots and AI

- Status: Draft v1

## Goals

Bots must be **smart and adaptive within a match**: they read the board, change plans when resources are scarce, stop trading with the leader, aim the bandit at whoever is winning, and race for or block longest road and largest army. They must do this **without cheating**.

## Information model: `PlayerView`

A bot never receives the full `GameState`. It receives a `PlayerView`: exactly what that seat is allowed to know.

- Public: board, pieces, bandit, played development cards, card **counts** per player, dice history, public events.
- Private: its own hand and its own unplayed development cards.
- Hidden: other players' hands and the development deck.

The same projection is what a multiplayer server will send each client (see [05-multiplayer-direction.md](05-multiplayer-direction.md)). Bots and humans are equal consumers of `PlayerView`.

## Bot interface

```csharp
public interface IBotStrategy
{
    Command Decide(PlayerView view, IReadOnlyList<Command> legalCommands, BotContext context);
}
```

- `legalCommands` comes from the engine's `GetLegalCommands`, so a bot can never produce an illegal move by construction.
- `BotContext` carries the bot's RNG stream (derived from the match seed, so matches stay deterministic), the time and iteration budget, its personality, and its opponent model.
- Bots answer trade proposals, propose trades (to the human and to other bots), choose discards, and choose bandit targets through the same command flow.

## Decision engines

### Stage 1: heuristic bot

It scores each legal command with weighted features and picks the best, with optional noise for lower difficulties.

Example features: expected production gain (pip count by resource), resource diversity, harbor synergy, distance to the next VP, blocking value against the leader, longest road and largest army race state, and hand size risk on a 7.

Why first: it is fast, predictable, and easy to test. It unblocks the whole game loop and the simulator, and it becomes the evaluation function and rollout policy for Stage 2.

### Stage 2: ISMCTS

Information Set Monte Carlo Tree Search handles hidden information by *determinization*: it samples plausible hidden states (opponent hands, deck order) consistent with the `PlayerView` and the opponent model, searches over them, and aggregates the results.

- It uses `GameState.Clone()` for simulations. The state is mutable with cheap cloning, chosen to avoid GC pressure (see [ADR 0006](../adr/0006-command-event-deterministic-engine.md)).
- The heuristic guides rollouts and prunes obviously bad moves to keep play human-like.
- Search runs off the main thread with a time or iteration budget.

### Opponent model

A card tracker infers the probability distribution of each opponent's hand from public events (production, trades, steals, discards, monopoly results). It feeds:

- ISMCTS determinization (sampling plausible hands),
- trade evaluation (what the opponent probably needs),
- bandit targeting.

## Difficulty and personality

| Difficulty | Engine | Budget (initial target, tunable) |
|---|---|---|
| Easy | Heuristic + noise | — |
| Normal | ISMCTS | ~1k iterations |
| Hard | ISMCTS + full opponent model | ~20k iterations or 2 s |

The budget scales down on mobile. Personalities are weight presets that bias evaluation, for example **Merchant** (trades often, values harbors), **Builder** (roads and expansion), and **Warlord** (knights and the bandit).

## Pacing and UX

- Bots think off the render thread. A minimum visible "thinking" time avoids instant, robotic moves.
- The animation queue shows bot actions just like human ones, with speed controls applying globally.

## Testing bots

| Test type | Example | Where it runs |
|---|---|---|
| Tactical puzzles | "Given fixture X with seed 42, Hard **must** move the bandit to the leader" / "**must** refuse this trade" | Unit tests (fast, deterministic) |
| Legality fuzz | Bots play thousands of seeded games, and no rejected command or invariant violation is allowed | Simulator (pre-commit runs a short batch) |
| Strength regression | "Hard beats Normal in >60% of 500 games" | Simulator tournament (on demand / nightly) |
| Performance budget | "Hard decision under 2 s on reference hardware" | Benchmark run (on demand) |

## Post-v1

- **Cross-match adaptation:** a local player profile (trade acceptance rates, preferred strategies) feeds the opponent model as a prior.
- Optional dynamic difficulty.
