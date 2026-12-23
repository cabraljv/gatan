# Session module

`com.camitan.session` provides the local match boundary for presentation and bot callers. It depends on bots, game, and foundation and does not reference Unity.

## Contract

- `IGameSession` forwards `GetLegalCommands(PlayerId)`, returns a seat-scoped `PlayerView`, and accepts commands through `SubmitCommand(GameCommand)`.
- `PlayerView` is defined in `Camitan.Game.Rules`; `LocalGameSession` constructs one for the requested viewer. It includes the board and bandit, phase and current command actor, public placements/cities/roads, public score and special-card stats, award holders and winner, the viewer's resource counts and total score, the viewer's own development cards by type (`OwnDevelopmentCards`, with the bought-this-turn subset in `OwnNewDevelopmentCards`), the match `Rules`, and bank counts. Opponent summaries expose only `DevelopmentCardCount`, never card types, resource types, or hidden victory-point cards.
- `CurrentPlayerId` identifies the seat expected to act in the current phase: setup placer, discarder, trade-offer target, or otherwise active player.
- A pending domestic trade offer is included as public information; the engine supplies response commands only to the targeted seat.
- An offer to everyone (`PendingOpenTrade`, rule R-TRD-06) is public with its answers. Each player who still has to answer also sees it as `PendingDomesticTrade`; `CurrentPlayerId` names the first of them. `BotTurnScheduler.ExecuteCommandFor` lets a bot answer out of that order.
- `LocalGameSession` owns a `GameEngine` and records only accepted commands. It does not expose mutable engine state or evaluate rules.
- `SaveToJson` emits a versioned header (seed, board generator identifier, layout, seat order, full `RulesConfig`) and command log. Schema version 2 stores every rules field (bank size, discard threshold, costs, piece supplies, development-deck counts, victory target, award thresholds, special-card points); schema 1 saves, which stored only the bank size, still load with `RulesConfig.Default` values for the missing fields. `LoadFromJson` rebuilds the setup and validates the entire log by deterministic replay. Serialization is in-memory; callers own file I/O. `LocalGameSession.BoardGenerator` exposes the match's generator so the app can offer a rematch of a loaded match with the same board kind.
- Replay currently supports the `starter` and `balanced-random` board generators and the command types implemented by the game package. Add a stable identifier before saving new generators or commands.

- `GameCommandCodec` is the one JSON shape of commands, used by saves and by the online protocol. `GameEventPrivacy.ForViewer` scopes events to a seat: other players' bought cards and stolen resources become `null`.

`BotTurnScheduler` coordinates configured bot seats over the same `IGameSession` boundary. It advances one legal bot command at a time and reports when control belongs to a human or the match has ended; bot logic itself receives only the game-owned `PlayerView` and legal commands.

## Verification

Run `dotnet test Packages/com.camitan.session/Tests~/Camitan.Session.Tests.csproj`. Contract tests cover information hiding, read-only projections, command forwarding, bot scheduling, invalid saves, and deterministic replay.

## References

- [ADR 0006: Command/event deterministic engine](../adr/0006-command-event-deterministic-engine.md)
- [ADR 0013: Replay-based saves](../adr/0013-replay-based-saves.md)
