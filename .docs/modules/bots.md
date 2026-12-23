# Bots module

`com.camitan.bots` contains pure strategies that choose among commands already declared legal by `GameEngine`. It depends on Foundation and Game, not Session or Unity.

## Contract

- `IBotStrategy.Decide` accepts only an immutable `PlayerView`, its legal-command list, and a `BotContext`.
- `BotContext` holds a deterministic random stream and a personality preset. Equal-score choices are stable for a fixed seed and do not depend on the incoming command-list order.
- `HeuristicBotStrategy` scores each legal command with integers; anything negative loses to ending the turn. Every decision starts from `BotSituation`, which reads only the `PlayerView`: it picks the purchase to save for (town, village, road, or development card, by worth against the estimated wait for the missing cards), and knows which cards are surplus, which village spots are open, where roads lead, bank ratios, and how close each rival is to winning.
- Plans drive spending: bank trades, development cards, bountiful years, and discards keep the cards the goal needs. Above the discard threshold spending beats saving.
- Roads are built toward the best reachable village spot (up to two more roads away), with spare cards, or to take the longest road.
- Trades are fair: a bot never gives more cards than it receives, never trades with a player within 2 VP of the target, and accepts what advances its goal or swaps a plentiful card for a scarce one. Proposals ask one needed card of a rival whose public production makes it likely to hold it.
- The bandit weighs villages and towns by pips and by the rival's victory points, and strongly avoids the bot's own buildings.
- The engine remains authoritative: a strategy returns a command from the supplied legal list and never applies it or accesses `GameState`.
- Personalities: Builder values villages and roads more, Merchant proposes and accepts more swaps and values harbors more, Warlord weighs stealing double, Balanced has no bias. In a 349-game batch with one of each they won 22–27% of matches.

## Verification

Run `dotnet test Packages/com.camitan.bots/Tests~/Camitan.Bots.Tests.csproj`. `HeuristicBotStrategyTests` covers setup placement, action priority, seeded ties, and invalid inputs; `HeuristicBotTacticsTests` holds one tactical puzzle per rule above (refused trades, bandit targets, road purpose, saving for a goal).

## References

- [ADR 0008: Fair bots via PlayerView](../adr/0008-bots-playerview-heuristic-then-ismcts.md)
- [Bot design](../design/02-bots-ai.md)
