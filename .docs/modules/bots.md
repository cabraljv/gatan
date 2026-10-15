# Bots module

`com.camitan.bots` contains pure strategies that choose among commands already declared legal by `GameEngine`. It depends on Foundation and Game, not Session or Unity.

## Contract

- `IBotStrategy.Decide` accepts only an immutable `PlayerView`, its legal-command list, and a `BotContext`.
- `BotContext` holds a deterministic random stream and a personality preset. Equal-score choices are stable for a fixed seed and do not depend on the incoming command-list order.
- `HeuristicBotStrategy` ranks setup locations using production pips, resource diversity, and harbor access. In play it favors expansion, cities, and development cards; chooses low-value cards to discard; uses the visible bandit target/victim and resource scarcity to guide tactics; and ends the turn only when no higher-value command is offered.
- The engine remains authoritative: a strategy returns a command from the supplied legal list and never applies it or accesses `GameState`.
- Current personality presets are Balanced, Builder, Merchant, and Warlord. Builder prioritizes roads, Merchant values domestic and maritime trades, and Warlord favors knight/bandit actions. Domestic response evaluates the pending public offer using only the bot's own hand.

## Verification

Run `dotnet test Packages/com.camitan.bots/Tests~/Camitan.Bots.Tests.csproj`. Tactical tests cover production-oriented setup placement, legal action prioritization, resource-aware trades, seeded tie behavior, and invalid inputs.

## References

- [ADR 0008: Fair bots via PlayerView](../adr/0008-bots-playerview-heuristic-then-ismcts.md)
- [Bot design](../design/02-bots-ai.md)
