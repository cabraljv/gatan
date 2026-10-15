# Command → Validation → Events

## Overview

```mermaid
sequenceDiagram
  participant P as Human input / Bot
  participant S as IGameSession
  participant E as GameEngine (core)
  participant Q as Animation queue (Unity)
  P->>S: Command (e.g. BuildRoad(player, edge))
  S->>E: Apply(command)
  alt invalid
    E-->>S: Rejected(reason)
    S-->>P: rejection (UI shows reason)
  else valid
    E->>E: mutate GameState
    E-->>S: DomainEvent[]
    S-->>Q: events + updated PlayerView
    Q->>Q: play sequences in order (1x / 2x / skip)
  end
```

## Concepts

| Concept | Description | Web analogy |
|---|---|---|
| `Command` | Serializable intent from a seat: `RollDice`, `BuildRoad`, `ProposeTrade`. Always carries `PlayerId`. | A `POST` request / Redux action |
| Validation | Rule handlers check the command against state. A failure returns `Rejected(reason)` and changes nothing. | Request validation → 400 |
| `DomainEvent` | Immutable fact: `DiceRolled`, `ResourceProduced`, `RoadBuilt`. Ordered. | Domain events / WebSocket messages |
| `GameState` | Mutable, encapsulated. Only the engine mutates it. Exposes `Clone()` for bots. | Server-side state |
| `PlayerView` | Read-only projection of state for one seat (hides others' hands, the deck). | API response filtered by the logged-in user |
| `GetLegalCommands(seat)` | Every legal command for a seat right now. Feeds UI highlighting and bots. | A permissions endpoint |
| RNG | Seeded, fixed-algorithm generator stored **inside** `GameState`. | Seeded `Math.random` |

## Engine API (sketch)

```csharp
public sealed class GameEngine
{
    public static GameEngine Create(MatchSetup setup);           // seed, RulesConfig, seats, board generator
    public Result<IReadOnlyList<DomainEvent>> Apply(Command command);
    public IReadOnlyList<Command> GetLegalCommands(PlayerId seat);
    public PlayerView GetView(PlayerId seat);
    public GameEngine Clone();                                    // for bot search
}
```

Rule logic is organized as **handlers per command type**, registered by feature folder (and later by expansion packages):

```csharp
internal interface ICommandHandler<TCommand> where TCommand : Command
{
    Result Validate(GameState state, TCommand command);
    void Execute(GameState state, TCommand command, IEventSink events);
}
```

## Determinism contract

Same seed + same `RulesConfig` + same command sequence ⇒ the same events and the same final state, on every runtime. This contract enables:

- **Saves** = header (seed, config, seats, schema version) + command log. Loading replays the log.
- **Golden replays** as regression tests.
- **Bug reports** that are reproducible from a log.
- **Multiplayer** where the server and clients agree.

See the pure-module constraints in [layers-and-modules.md](layers-and-modules.md).

## Presentation side

- The session publishes events **after** the engine has resolved them. Presentation never asks the rules anything except through `PlayerView` and `GetLegalCommands`.
- An **event presenter registry** maps each event type to a presenter that returns a playable sequence (tween, Timeline, or a composite).
- The **animation queue** plays sequences in order and applies the global speed. "Skip" fast-forwards every sequence to its end state.
- The input layer translates semantic actions (tap on an edge while "Build Road" is armed) into a `Command`, and only offers targets present in `GetLegalCommands`.
- Bots run off the main thread inside the session. Their commands produce events exactly like a human's.

## Testing shape

```csharp
// Given: Blue has 1 wood and 1 brick, and edge 12 is legal
// When:  BuildRoad(Blue, edge 12)
// Then:  events == [ResourcesSpent(Blue, Wood, Brick), RoadBuilt(Blue, 12)]
```

Test helpers (`GameStateBuilder`, `Given/When/Then` assertions) live with the `game` module's tests and are shared through a test-utilities project.
