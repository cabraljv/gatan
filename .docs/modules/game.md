# Game module

## Purpose and boundaries

`com.camitan.game` owns deterministic, engine-independent game rules and board data. It may depend on `com.camitan.foundation`; it must not reference Unity, bots, session, presentation, or App.

## Public API and contracts

- `BoardLayout` stores unique axial hex positions, derives the board frame, and validates harbor slots against boundary edges. `CreateStandard()` returns the 19-hex radius-two layout with nine harbor slots.
- `BoardTopology.Derive(layout)` creates stable integer-keyed vertices, edges, and boundary edges from the supplied hex set. The topology does not assume the standard board shape.
- `BoardDefinition` stores the layout, ordered `BoardHex` values, harbor assignments, and the bandit's initial position. It requires exactly one desert, tokens on every producing hex, and the bandit on the desert.
- `IBoardGenerator.Generate(layout, seed)` assigns terrains, number tokens, and harbors. `StarterBoardGenerator` uses fixed standard data. `BalancedRandomBoardGenerator` uses `DeterministicRandom` and supports any 19-hex layout with nine harbor slots.
- Standard generators use four forests, pastures, and fields; three hills and mountains; one desert; the standard 18-token distribution; four generic harbors and one specific harbor for each resource.
- The balanced generator rejects repeated adjacent numbers and adjacent 6/8 tokens. The desert receives no token. Generation is reproducible for the same seed.
- `MatchSetup` carries the seed, `RulesConfig`, layout/generator, player IDs, and an optional explicit seat order. Otherwise seat order is shuffled deterministically from the seed.
- `GameEngine.Create(setup)` starts the match. `GetLegalCommands(playerId)` returns deterministic concrete commands for the current state; `Apply(command)` validates membership in that list and returns `Result<IReadOnlyList<GameEvent>>`. `Clone()` copies both state and deterministic dice stream for replay/session checkpoints.
- Setup places settlement/road pairs in forward then reverse snake order. The second settlement grants one resource per adjacent producing hex, limited by bank stock. After setup, the active player rolls two seeded d6, production resolves by resource, and `EndTurnCommand` advances the seat.
- If the bank cannot satisfy a resource's total demand and multiple players are affected, nobody receives that resource. If exactly one player is affected, that player receives the remaining cards up to their demand.
- `GameState` exposes read-only board, topology, phase, active/setup position, seat order, players and their resource/placement snapshots, and bank counts. Only `GameEngine` can mutate it.
- `PlayerView` and `PublicPlayerView` are immutable, engine-independent projections in `Camitan.Game.Rules`. Public summaries expose settlement/city vertices, road edges, longest-road length, played knights, public victory points, hand size, and `DevelopmentCardCount` (unplayed development cards held) without resource types, card types, or deck contents. `PlayerView` adds the viewer's resource types and total VP, board/bandit position, award holders, and winner, plus `OwnDevelopmentCards` (every unplayed card the viewer holds, including victory-point cards and cards bought this turn), `OwnNewDevelopmentCards` (the subset bought this turn, not yet playable), and `Rules` (the match's `RulesConfig`). The new constructor parameters are optional and default to empty dictionaries, `0`, and `RulesConfig.Default`.
- A pending domestic trade offer is public and included in `PlayerView`; only the targeted player receives legal response commands, and accepting is legal only while it holds the requested cards. Legal proposals are bounded by the target's public hand size, never by its actual cards, so they reveal nothing hidden.
- `RulesConfig` owns resource bank size, discard threshold, all build and development-card costs, piece supplies, development-deck composition, victory target, longest-road and largest-army thresholds, and special-card victory points (longest road and largest army; a victory-point card is always worth 1 VP). The engine reads these values for both legal-command generation and resolution.
- Implemented commands include setup, roll/end-turn, building, maritime and domestic trade, discard/bandit, and all four playable development-card effects. `GetLegalCommands(playerId)` returns the concrete actions for the current phase, including legal discard choices, bandit targets/victims, and response choices.
- On a 7, the engine resolves discards before bandit movement and one deterministic random theft. A knight starts bandit movement without discards. Road building allows up to two free connected roads; year of plenty and monopoly conserve player/bank resources.
- `GameState` exposes read-only `GetNewDevelopmentCards(player)` (cards bought during the current turn), `GetVictoryPoints`, `GetLongestRoadLength`, `LongestRoadHolder`, `LargestArmyHolder`, `GetPlayedKnightCount`, and `Winner`. Longest road respects opponent buildings as breaks; award ties remain with the incumbent and broken awards are set aside when no unique eligible player leads. Victory is declared on an owner's turn once they reach the configured target; `GameWonEvent` reports the final score and revealed victory-point card count.
- Setup and turn/build/trade/bandit/card commands emit typed domain events. Failed commands do not mutate state; successful commands preserve resource conservation between the bank and players.
- Main-phase legal commands include `BuildRoadCommand`, `BuildSettlementCommand`, `UpgradeSettlementToCityCommand`, `BuyDevelopmentCardCommand`, `MaritimeTradeCommand`, and `EndTurnCommand`. Building costs and supply are validated before mutation; roads extend the player's network without passing through an opponent's building, and settlements require road connection plus the distance rule. A city replaces a settlement and returns its piece to supply. Cities produce two resources per adjacent matching hex.
- Maritime trades exchange one resource type for another at the best owned harbor rate: 4:1 bank, 3:1 generic, or 2:1 matching specific resource. The output resource must be available in the bank.
- The standard development deck contains 25 cards (14 knights, 5 victory points, and two each of road building, year of plenty, and monopoly). Cards are drawn by a seeded random index from remaining counts; the engine exposes only the remaining count, not deck order. The purchase event identifies the result for owner-private session projection.

## Internal structure

Board values and topology live under `Runtime/Board/`. The package assembly is `Camitan.Game` and references `Camitan.Foundation` only.

## Testing

`Tests~/Camitan.Game.Tests.csproj` references the Runtime project and Foundation project for isolated .NET tests; Coverlet collects line coverage. `BoardRulesTests` covers R-BRD-01 through R-BRD-05, including topology on nonstandard shapes and balanced layouts across fixed seeds. `GameFlowTests` covers setup, turn order, dice, production and bank shortage, R-ROB/R-DEV/R-VIC/R-TRD behaviors, configurable costs/awards, building, piece supply, development-card draws, and harbor trades.

## Extension points

Use `BoardLayout` and `IBoardGenerator` to add another layout or deterministic generator without changing topology derivation.

## Related ADRs

- [0004 — Modular UPM packages](../adr/0004-modular-upm-packages.md)
- [0005 — Pure core tested with dotnet](../adr/0005-pure-core-tested-with-dotnet.md)
- [0006 — Command/event deterministic engine](../adr/0006-command-event-deterministic-engine.md)

Production events carry per-tile source amounts (`ResourceProducedEvent.Sources`) for actual bank payouts. Presentation consumes this attribution without recalculating production. Partial payouts are attributed in sorted hex order.
